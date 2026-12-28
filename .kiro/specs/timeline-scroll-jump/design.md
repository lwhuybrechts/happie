# Bugfix Design: Timeline scroll jump when months are loaded

## Overview

`TimelineChart` loads an earlier month when the scroll position gets within 540 px of the left edge. After the new days are prepended, the browser keeps the numeric `scrollLeft`, so the visible area would move left by the width of the new days. The component tries to compensate with `happie.timelineChart.adjustScroll`, which adds `addedDays * CellWidth` pixels to `scrollLeft`. Users now see the chart jump left, so this compensation is lost or applied at the wrong moment.

Key decisions:

- Compensate with the measured change of `scrollWidth` in JavaScript instead of a value computed in C#. This is exact whatever the layout, and does not depend on `OnParametersSet` having seen the right state.
- Keep the guard against concurrent loads active until the compensation is done, so a scroll event produced by the compensation cannot start the next load early.
- Treat empty months like any other month. Commit `acb7195` made empty months loadable, and the fix must not depend on the loaded month containing data.

## Glossary

- **Bug_Condition (C)**: An earlier month has been prepended to the chart, so the rendered date range grows to the left.
- **Property (P)**: The days visible before the prepend stay at the same horizontal position on screen afterwards.
- **Preservation**: Initial scroll to the right edge, month loading, the floor stop, and all non-scroll behavior of the chart.
- **Visible anchor**: The date column at the left edge of the scrollable data area, used to check that the view did not move.

## Bug Details

### Bug Condition

The bug occurs when `OnLoadMore` completes and `StartDate` moves to an earlier date, so `_visibleDates` grows. It occurs whether or not the loaded month has cooking days.

```
FUNCTION isBugCondition(input)
  INPUT: input of type TimelineLoadEvent (previousStartDate, newStartDate, scrollLeftBefore)
  OUTPUT: boolean

  RETURN input.newStartDate < input.previousStartDate
END FUNCTION
```

### Examples

- The chart shows 1 to 30 June and `scrollLeft` is 100. May is loaded. Expected: 1 June stays at the same x position. Actual: `scrollLeft` stays near 100 and the view shows days in May.
- The loaded month is empty (no cooking days). Expected and actual are the same as above.
- After a compensated load, `scrollLeft` is still at or below 540, so the next month loads immediately. Expected: the visible days still do not move.

## Expected Behavior

### Preservation Requirements

- The chart scrolls to the right edge on first render (3.1).
- Scrolling near the left edge with `CanLoadMore` true loads one previous month and merges it into the rows (3.2).
- Loading stops at the timeline floor (3.3).
- Vertical scrolling, expand and collapse, and long-press labels are unchanged (3.4).
- `DishStatsPage` keeps working through the shared component (3.5).

### Correct Behavior

For every load event where the bug condition holds, the visible anchor has the same on-screen x position (within 1 px) after the load as before it, and the next load only starts after the position is restored (2.1, 2.2, 2.3).

## Hypothesized Root Cause

The compensation in `TimelineChart.razor` is fragile in these places:

1. `OnParametersSet` only sets `_needsScrollAdjust` when `_isLoadingMore` is true and `_visibleDates.Count` grew. The flag is reset in `OnScrolledToLeftEdge` right after `OnLoadMore.InvokeAsync()` returns, which is before the asynchronous `adjustScroll` call has run. A parameter pass with the new dates that arrives after the reset skips the compensation entirely.
2. The compensation is an asynchronous JS interop call made after render. Between the render (the days have moved) and the call, the browser can paint and fire scroll events, and on iOS momentum scrolling is cancelled when `scrollLeft` is set.
3. The compensation value is `addedDays * 18`, while the real width change comes from the layout. Any difference moves the view.
4. The load threshold (540 px) equals about one month. After a correct compensation of a 28 to 30 day month, `scrollLeft` can still be at or below the threshold, so the handler starts the next load as soon as `_isLoadingMore` is false. Now that empty months load too, this chain no longer ends at the first empty month.

The first implementation step is an exploration test that reproduces the jump on unfixed code. If it shows a different cause than listed here, update this section before changing the code.

## Correctness Properties

Randomized testing does not fit this fix, because the behavior is browser layout and scroll position. The properties below are checked with example-based end-to-end and component tests.

### Property 1: Visible days stay in place when a month is prepended

_For any_ load event where `isBugCondition` holds, the fixed chart SHALL keep the visible anchor at the same on-screen x position (within 1 px) after the month is rendered, including when the month has no cooking days, and SHALL not start another load before the position is restored.

**Validates: Requirements 2.1, 2.2, 2.3**

### Property 2: Other chart behavior is unchanged

_For any_ interaction where `isBugCondition` does not hold (initial render, scroll without loading, `CanLoadMore` false, vertical scroll, expand and collapse, long press), the fixed chart SHALL behave as the original chart.

**Validates: Requirements 3.1, 3.2, 3.3, 3.4, 3.5**

## Fix Implementation

### Changes Required

**File**: `Happie.Web/wwwroot/index.html` (`happie.timelineChart`)

- `init(scrollElement, dotNetRef)`: after scrolling to the right edge, store `scrollElement._timelineScrollWidth = scrollElement.scrollWidth`.
- The scroll handler refreshes `_timelineScrollWidth` while no load is running, so the stored width matches the width before the next prepend.
- `adjustScroll(scrollElement)` replaces `adjustScroll(scrollElement, pixelsToAdd)`. It computes `delta = scrollWidth - _timelineScrollWidth`, adds `delta` to `scrollLeft` when `delta > 0`, and stores the new `scrollWidth`.
- `dispose` clears the stored width.

**File**: `Happie.Web/Components/TimelineChart.razor`

- Remove `_previousDateCount` and the `addedDays * CellWidth` calculation. `CellWidth` stays for the month label widths.
- Keep `_needsScrollAdjust`, set in `OnParametersSet` whenever `_visibleDates.Count` grew and a load is in progress.
- `OnAfterRenderAsync` calls `adjustScroll(_scrollRef)` when `_needsScrollAdjust` is set, and then resets `_isLoadingMore` in a `finally` block.
- `OnScrolledToLeftEdge` resets `_isLoadingMore` itself only when the load added no days (null response or exception in the parent), so later scrolling can retry.

No change is needed in `HousemateStatsPage.razor` or `DishStatsPage.razor`. No data model or API change.

### Error handling

- A missing or disposed scroll element makes the JS functions return without effect, as today.
- If `delta <= 0`, `scrollLeft` is left alone.
- A JS interop failure must not leave `_isLoadingMore` set.

## Testing Strategy

### Validation Approach

First reproduce the bug on unfixed code, then verify the fix and the preserved behavior. Read `testing-conventions.md` and `bunit-testing.md` before writing tests.

### Exploratory Bug Condition Checking

Playwright end-to-end test in `Happie.E2ETests`: open a housemate statistics page with history across several months, scroll the chart to the left edge, wait for the month to load, and assert that the visible anchor keeps its x position (within 1 px). Include a case where the loaded month has no cooking days. This test must fail on unfixed code.

### Fix Checking

The exploratory test passes after the fix. A bUnit test with a JS interop mock verifies that `adjustScroll` is called once after the dates grow, not when they do not grow, and that a further edge notification is ignored until `adjustScroll` has completed.

### Preservation Checking

bUnit tests for `TimelineChart` that pass on unfixed code: `init` is called on first render, one edge notification invokes `OnLoadMore` once, no load happens when `CanLoadMore` is false, and the rendered columns match `StartDate` to `EndDate`.

### Unit and Integration Tests

Run the existing `Happie.Web.Tests` project and the screenshot flow for the stats pages (`StatsActions` waits for `scrollLeft > 0`).

## Requirement coverage

| Clause | Covered by |
|---|---|
| 1.1, 2.1 | JS `adjustScroll` with measured delta, end-to-end exploration test |
| 1.2, 2.2 | Same path for empty months, end-to-end case with an empty month |
| 1.3, 2.3 | `_isLoadingMore` reset after the compensation, bUnit test on call order |
| 3.1 | `init` unchanged, bUnit and end-to-end preservation tests |
| 3.2, 3.3 | `OnScrolledToLeftEdge` and `CanLoadMore` unchanged, bUnit preservation tests |
| 3.4 | Untouched code paths, existing tests |
| 3.5 | Shared component, end-to-end check on `DishStatsPage` |
