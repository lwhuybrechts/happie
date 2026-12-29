# Bugfix Design: Timeline scroll jump when months are loaded

## Overview

`TimelineChart` loads an earlier month when the scroll position gets within 540 px of the left edge. After the new days are prepended, the browser keeps the numeric `scrollLeft`, so the visible area moves left by the width of the new days.

Two approaches were tried and rejected (see below). The current approach avoids the cause: the total width of the chart is constant from the start. The scroll container stays LTR. The chart reserves the width of all months that are not loaded yet with one placeholder block left of the loaded columns. Loading a month replaces the same amount of placeholder width with real columns. Nothing visible moves, so no `scrollLeft` write is needed.

Key decisions:

- `TimelineChart` gets a parameter `FloorDate` (`DateOnly?`). Both stats pages already compute `_timelineFloor` (the 1st of the month of the first cooked date) on the first load, before the chart renders, and pass it as `FloorDate`.
- When `FloorDate` is earlier than `StartDate`, the header (month row and day row) and every data row render one placeholder block with a width of `(StartDate - FloorDate in days) * CellWidth`.
- The scroll container is LTR again. The RTL CSS, `refreshSticky`, and all scroll compensation code are removed.
- `init` scrolls once to the right edge (`scrollLeft = scrollWidth`) before any user interaction.
- The load trigger is based on the placeholder: the JS notifies .NET when `scrollLeft <= placeholderWidth + 540`.
- Empty months are treated like any other month (commit `acb7195`). The fix does not depend on the loaded month containing data.

### Rejected: scroll compensation

Compensating `scrollLeft` after the prepend (delta of `scrollWidth`, with or without the momentum trick) is rejected for these reasons:

- iOS drops a `scrollLeft` write during momentum scrolling. Interrupting momentum with `overflow-x: hidden` makes the write stick but stops the fling, which feels broken (iPhone test).
- The Chromium end-to-end exploration test (task 1) passed even on unfixed code, because Chromium keeps the position when scrolling is not in momentum. The bug is iOS specific and cannot be reproduced in the Playwright setup. Only a real iPhone test shows it.

### Rejected: RTL scroll container

A scroll container with `direction: rtl` (and `direction: ltr` on the grid) keeps the position when columns are added on the left, without any scroll write. The iPhone test confirmed that the jump is gone and that momentum works. It was rejected because of a sticky bug on iOS Safari:

- The sticky label column (dish or housemate names) shows briefly after load, then disappears. The dots then show where the labels should be. The labels come back on the first user scroll.
- Most likely cause: the WebKit asynchronous scrolling layer positions horizontal `position: sticky` elements wrongly in an RTL scroller until the first scroll.
- A `refreshSticky` nudge of 1 px in `init` before user interaction (task 5.5) did not fix it. A fix that needs a user scroll or a scroll write during interaction brings back the problems of the first approach.
- A second drawback: the desktop vertical scrollbar moved to the left side of the chart.

## Glossary

- **Bug_Condition (C)**: An earlier month has been prepended to the chart, so the rendered date range grows to the left.
- **Property (P)**: The days visible before the prepend stay at the same horizontal position on screen afterwards.
- **Preservation**: Initial position at the right edge, month loading, the floor stop, labels visible after load, and all non-scroll behavior of the chart.
- **Visible anchor**: The date column at the left edge of the scrollable data area, used to check that the view did not move.
- **FloorDate**: The 1st of the month of the first cooked date. The earliest date the chart can show.
- **Placeholder**: One block between the label and separator cells and the first loaded column, with a width of `(StartDate - FloorDate in days) * CellWidth`. It stands for the months that are not loaded yet.

## Bug Details

### Bug Condition

The bug occurs when `OnLoadMore` completes and `StartDate` moves to an earlier date, so `_visibleDates` grows and the content width grows. It occurs whether or not the loaded month has cooking days. It is visible on iOS during or right after a fling.

```
FUNCTION isBugCondition(input)
  INPUT: input of type TimelineLoadEvent (previousStartDate, newStartDate, scrollLeftBefore)
  OUTPUT: boolean

  RETURN input.newStartDate < input.previousStartDate
END FUNCTION
```

### Examples

- The chart shows 1 to 30 June and the user flings to the left. May is loaded. Expected: 1 June stays at the same x position. Actual on iOS: the view moves to a position in May or earlier.
- The loaded month is empty (no cooking days). Expected and actual are the same as above.
- After a load, the position is still within 540 px of the placeholder end, so the next month loads. Expected: months still load one at a time and the visible days do not move.

## Expected Behavior

### Preservation Requirements

- The chart shows the right edge (most recent dates) on first render (3.1).
- Scrolling near the left edge with `CanLoadMore` true loads one previous month and merges it into the rows (3.2).
- Loading stops at the timeline floor (3.3).
- Vertical scrolling, expand and collapse, and long-press labels are unchanged (3.4).
- `DishStatsPage` keeps working through the shared component (3.5).
- The label column and month labels are visible right after load, before the user scrolls (3.6).

### Correct Behavior

For every load event where the bug condition holds, the visible anchor has the same on-screen x position (within 1 px) after the load as before it, without any scroll write, and the next load only starts after the loaded month has been rendered (2.1, 2.2, 2.3).

## Hypothesized Root Cause

1. Prepending columns on the left of a scroll container with the LTR origin keeps `scrollLeft`, so the visible content shifts right by the added width, which looks like a jump to the left. The content width changes at the moment of the load.
2. A compensating `scrollLeft` write comes after the render, through an asynchronous interop call. On iOS, momentum scrolling overrides or drops a write made during a fling.
3. Stopping momentum to make the write stick (`overflow-x: hidden`) removes the fling, which is the abrupt stop reported on the iPhone.
4. Moving the scroll origin to the right edge (RTL) avoids the correction, but triggers a WebKit sticky positioning bug (see Rejected: RTL scroll container).

Cause 2 and 3 are confirmed by the iPhone test. They cannot be reproduced in Chromium, which is why the exploration test passed on unfixed code. The root issue is that the content width changes while the user scrolls. With a constant width, no position correction is needed and the origin can stay at the left edge.

## Correctness Properties

Randomized testing does not fit this fix, because the behavior is browser layout and scroll position. The properties below are checked with example-based end-to-end and component tests, plus a manual iPhone test.

### Property 1: Visible days stay in place when a month is prepended

_For any_ load event where `isBugCondition` holds, the fixed chart SHALL keep the visible anchor at the same on-screen x position (within 1 px) after the month is rendered, including when the month has no cooking days, without writing `scrollLeft`, and SHALL not start another load before the loaded month is rendered.

**Validates: Requirements 2.1, 2.2, 2.3**

### Property 2: Other chart behavior is unchanged

_For any_ interaction where `isBugCondition` does not hold (initial render, scroll without loading, `CanLoadMore` false, vertical scroll, expand and collapse, long press, label column after load), the fixed chart SHALL behave as the original chart.

**Validates: Requirements 3.1, 3.2, 3.3, 3.4, 3.5, 3.6**

## Fix Implementation

### Changes Required

**File**: `Happie.Web/Components/TimelineChart.razor.css`

- Remove `direction: rtl` from `.timeline-chart__scroll` and `direction: ltr` from `.timeline-chart__grid`. The desktop vertical scrollbar goes back to the right side, so the expand button offset needs no extra consideration.
- Add a class `.timeline-chart__placeholder` for the placeholder blocks. The width comes from an inline style. The placeholder is a flex item that does not shrink.
- Faint day lines: use a `repeating-linear-gradient` with a period of 18 px (`CellWidth`) and the existing CSS color variables, so light and dark theme both work. The placeholder then looks like empty days.

**File**: `Happie.Web/Components/TimelineChart.razor`

- New parameter `FloorDate` (`DateOnly?`).
- A placeholder is shown when `FloorDate` has a value and is earlier than `StartDate`. Placeholder days = `StartDate.DayNumber - FloorDate.DayNumber`. Width = days * `CellWidth`.
- Render one placeholder block in the month row, the day row, and every data row, right after the sticky label and separator cells and before the first loaded column. Total content width is `(EndDate - FloorDate + 1) * CellWidth` plus the label column, constant from the start.
- Month labels for the placeholder range: if the existing month label logic can be reused for the range `FloorDate` to `StartDate - 1` with little code, render the month segments in the month row placeholder. Otherwise keep the month row placeholder blank and note it in the task result.
- When `FloorDate` is null or `>= StartDate`: no placeholder and behavior as before. `CanLoadMore` stays false then.
- Remove the `refreshSticky` call and its interop usage. Keep `_isLoadingMore` as the guard against double loads. `OnScrolledToLeftEdge` sets it before `OnLoadMore.InvokeAsync()` and resets it in a `finally` block after the callback completes.
- After a render that grows the loaded range, ask the JS to re-check the trigger (see below).

**File**: `Happie.Web/wwwroot/index.html` (`happie.timelineChart`)

- `init(scrollElement, dotNetRef)`: restore the one-time scroll to the right edge (`scrollLeft = scrollWidth`). This runs before any user interaction.
- Remove `refreshSticky`, its listeners, and its flags. Remove the RTL distance formula.
- Placeholder width: read it from the DOM. The JS queries `.timeline-chart__placeholder` in the header month row (`scrollElement.querySelector`) and uses its `offsetWidth`. No placeholder element means width 0. This avoids a new parameter and an extra interop call, and the DOM always shows the current width.
- Scroll handler: notify .NET when `scrollLeft <= placeholderWidth + 540`. The sticky label column covers the left part of the viewport, so the first visible loaded column is at `scrollLeft` equal to the placeholder width.
- Keep the JS gate: set on notification, release after the interop call settles and two animation frames, so the render of the new columns has been applied before the next check.
- Re-check after a load: when the gate is released (and after the render that follows a load), run the same check once without a scroll event. The user may already be inside the placeholder after a fast fling, so a chained load can start. Requirement 2.3 stays: the gate and `_isLoadingMore` ensure that the next load starts only after the previous month has rendered.
- `dispose` removes the listener and clears the gate.
- `resetVerticalScroll` and `isLabelTruncated` are not affected.

**Pages**: `HousemateStatsPage.razor` and `DishStatsPage.razor` pass `FloorDate="_timelineFloor"`. The pages keep deciding how many months are loaded at once and the new `StartDate`. No API change and no data model change.

### Known trade-offs

- During a fast fling over a long history, the user can briefly see empty placeholder days while a month loads.
- The placeholder day lines are a visual hint only. They do not show whether a day had cooking activity.

### Error handling

- A missing or disposed scroll element makes the JS functions return without effect, as today.
- A failure in `OnLoadMore` must not leave `_isLoadingMore` or the JS gate set. The `finally` block and the release after the interop promise settles (success or failure) cover this.

## Testing Strategy

### Validation Approach

Read `testing-conventions.md` and `bunit-testing.md` before writing tests. Chromium cannot reproduce the iOS momentum behavior, so the Playwright tests prove only that the layout is correct (the anchor does not move, the right edge is shown first, the left side triggers loads, labels are visible after load). The iPhone test over LAN is the real check for the momentum behavior and the sticky labels.

### Exploratory Bug Condition Checking

Done in task 1. The test passed on unfixed code in Chromium (see Rejected: scroll compensation) and is kept as a layout regression test.

### Fix Checking

- bUnit `TimelineChartTests`: the placeholder width equals days * 18 when `FloorDate < StartDate`. No placeholder when `FloorDate` is null or `>= StartDate`. The total width stays constant when `StartDate` moves earlier. No scroll function is called when the start date changes. `_isLoadingMore` is reset when `OnLoadMore` completes or throws, and a second notification during a running load is ignored. The `refreshSticky` test is removed.
- End-to-end `TimelineScrollJumpTests` with LTR coordinates: the left side is reached with `scrollLeft` near the placeholder end, the anchor column keeps its x position within 1 px after a load, also for an empty month.
- Manual: test on an iPhone over LAN. The labels must be visible right after load, a fling to the left must continue smoothly through a month load, and the chart must start at the most recent dates.

### Preservation Checking

- bUnit tests that pass today stay: `init` is called on first render, one edge notification invokes `OnLoadMore` once, no load when `CanLoadMore` is false, and one column per day.
- End-to-end `DishStatsTimelinePreservationTests`: the chart starts at the right edge (distance from the right edge is `scrollWidth - clientWidth - scrollLeft`, and 0 at the start) and loads earlier months.
- Keep the end-to-end check that the sticky label column stays at the left edge of the chart while scrolled, and that day columns run in ascending order from left to right. Add a check that the label column is visible right after load, without scrolling.

### Unit and Integration Tests

Run the whole `Happie.Web.Tests` project and the screenshot flow for the stats pages. `StatsActions` goes back to waiting for `scrollLeft > 0`.

## Requirement coverage

| Clause | Covered by |
|---|---|
| 1.1, 2.1 | Constant width with placeholder, end-to-end anchor test, iPhone test |
| 1.2, 2.2 | Same path for empty months, end-to-end case with an empty month |
| 1.3, 2.3 | `_isLoadingMore` and JS gate released after the load, bUnit tests on guard behavior |
| 3.1 | `init` scrolls to the right edge, end-to-end preservation test |
| 3.2, 3.3 | `OnScrolledToLeftEdge`, `CanLoadMore`, placeholder trigger, bUnit and end-to-end tests |
| 3.4 | Untouched code paths, existing tests, sticky column check |
| 3.5 | Shared component, end-to-end check on `DishStatsPage` |
| 3.6 | LTR container (no RTL sticky bug), end-to-end check right after load, iPhone test |
