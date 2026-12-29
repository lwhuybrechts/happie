# Implementation Plan

## Overview

Fix the timeline chart so that loading an earlier month keeps the visible days in place. Order: reproduce, preserve, fix, verify.

## Tasks

- [x] 1. Write the bug condition exploration test
  - Read `testing-conventions.md` first.
  - Add a Playwright end-to-end test in `Happie.E2ETests`: open a housemate statistics page with history across several months, scroll the timeline chart to the left edge, wait for the earlier month to load, and assert that the date column at the left of the data area keeps its x position within 1 px.
  - Add a second case where the loaded month has no cooking days.
  - Run on unfixed code. The test MUST fail; the failure confirms the bug and the root cause in `design.md`.
  - _Requirements: 1.1, 1.2, 1.3_

- [x] 2. Write preservation tests (before the fix)
  - Read `testing-conventions.md` and `bunit-testing.md` first.
  - [x] 2.1 Add bUnit tests for `TimelineChart` in `Happie.Web.Tests`
    - `happie.timelineChart.init` is called on first render.
    - One edge notification invokes `OnLoadMore` once.
    - No load happens when `CanLoadMore` is false.
    - The rendered columns match `StartDate` to `EndDate`.
    - Run on unfixed code. The tests MUST pass.
    - _Requirements: 3.1, 3.2, 3.3_
  - [x] 2.2 Add an end-to-end preservation check for `DishStatsPage`
    - The chart starts scrolled to the right edge and loads earlier months.
    - Run on unfixed code. The check MUST pass.
    - _Requirements: 3.1, 3.5_

- [x] 3. Fix the scroll jump when months are loaded
  - [x] 3.1 Update `happie.timelineChart` in `Happie.Web/wwwroot/index.html`
    - Store the scroll width in `init` and refresh it in the scroll handler while no load runs.
    - Change `adjustScroll(scrollElement)` to add the measured `scrollWidth` delta to `scrollLeft` when the delta is positive, and store the new width.
    - Clear the stored width in `dispose`.
    - _Requirements: 2.1, 2.2_
  - [x] 3.2 Update `Happie.Web/Components/TimelineChart.razor`
    - Remove `_previousDateCount` and the `addedDays * CellWidth` calculation.
    - Call `adjustScroll(_scrollRef)` in `OnAfterRenderAsync` and reset `_isLoadingMore` afterwards in a `finally` block.
    - Reset `_isLoadingMore` in `OnScrolledToLeftEdge` only when the load added no days.
    - Follow `ui-conventions.md` and the coding conventions (braces, comments, CRLF).
    - _Requirements: 2.1, 2.2, 2.3_
  - [x] 3.3 Add a bUnit test for the fix
    - `adjustScroll` is called once after the dates grow and not when they do not grow.
    - An edge notification during the compensation is ignored.
    - _Requirements: 2.3_
  - [x] 3.4 Verify the bug condition exploration test now passes
    - Re-run the tests from task 1; they MUST pass.
    - _Requirements: 2.1, 2.2, 2.3_
  - [x] 3.5 Verify the preservation tests still pass
    - Re-run the tests from task 2; they MUST pass.
    - _Requirements: 3.1, 3.2, 3.3, 3.4, 3.5_

- [x] 4. Checkpoint
  - Run `Happie.Web.Tests` and the stats screenshot flow, check `git diff --check main`, and ask the user if questions arise.

- [x] 5. Replace the scroll compensation with an RTL scroll container
  - Background: the iPhone test showed that writing `scrollLeft` during a fling does not work on iOS (see `design.md`). The browser must keep the position instead.
  - Before the first code change, read `screenshot-comparison.md` and ask the user for the screenshot mode and whether `before` screenshots are needed. The change alters how the chart looks on desktop (scrollbar side).
  - [x] 5.1 Update `Happie.Web/Components/TimelineChart.razor.css`
    - Read `ui-conventions.md` first.
    - Add `direction: rtl` to `.timeline-chart__scroll` and `direction: ltr` to `.timeline-chart__grid`.
    - Check that the sticky label column, separator, and month labels still work, and that nothing else assumes LTR scroll coordinates.
    - Adjust the expand button offset only if it is a one-line change; otherwise keep it and note the scrollbar trade-off.
    - _Requirements: 2.1, 2.2, 3.4_
  - [x] 5.2 Update `happie.timelineChart` in `Happie.Web/wwwroot/index.html`
    - Read `ui-conventions.md` first.
    - `init`: remove the initial scroll write and verify in the browser that an RTL container starts at the right edge.
    - Scroll handler: notify when `scrollWidth - clientWidth + scrollLeft <= 540`.
    - Keep a simplified gate: set on notification, release after the interop call settles and two animation frames.
    - Remove `adjustScroll`, the stored width, the `_timelineAdjusted` flag, and the momentum trick. Clear the gate in `dispose`.
    - _Requirements: 2.1, 2.2, 2.3, 3.1, 3.2, 3.3_
  - [x] 5.3 Clean up `Happie.Web/Components/TimelineChart.razor`
    - Read `ui-conventions.md` and the coding conventions (braces, comments, one blank line between members, CRLF) first.
    - Remove `_needsScrollAdjust`, `_isAdjustingScroll`, `_previousStartDate`, and the `adjustScroll` call.
    - Keep `_isLoadingMore` and reset it in a `finally` block after `OnLoadMore` completes.
    - _Requirements: 2.3, 3.2_
  - [x] 5.4 Update `Happie.Web.Tests/Components/TimelineChartTests.cs`
    - Read `testing-conventions.md`, `bunit-testing.md`, and the coding conventions first.
    - Remove the `adjustScroll` setup and helpers, and replace `..._CallsAdjustScrollOnceWithElementOnly` (during and after the callback), `..._NoDaysAdded_DoesNotCallAdjustScroll`, and `..._DuringScrollCompensation_IgnoresEdgeNotification` with tests that fit the new behavior: no scroll function is called when the start date changes, `_isLoadingMore` is reset after `OnLoadMore` completes or throws, and a second notification during a running load is ignored.
    - Keep the preservation tests (`init` once, one `OnLoadMore`, `CanLoadMore` false, one column per day).
    - _Requirements: 2.3, 3.1, 3.2, 3.3_
  - [x] 5.5 Show the label column on first load in iOS Safari
    - Found in the iPhone test: on the housemate stats page the dish names in the sticky label column are not visible after the page loads. They appear as soon as the user scrolls, and stay correct after that.
    - Likely cause: WebKit does not compute the position of `position: sticky; left: 0` elements in an RTL scroll container until the first scroll event, so the labels stay at their in-flow position at the far left of the content, outside the visible area. Rows that render after `init` (data arriving later) may make it worse.
    - Read `ui-conventions.md` and the coding conventions first.
    - Fix without writing `scrollLeft` during a user scroll. Preferred: in `happie.timelineChart.init`, force WebKit to recompute sticky positions once layout is done, for example by setting `scrollLeft` to `-1` and back to `0` in a `requestAnimationFrame`. Repeat when the rows render after `init`, but only while the user has not touched or scrolled the chart yet (track this with a flag set on the first `touchstart`, `wheel` or user scroll). Never do it after the user started scrolling, so momentum is never interrupted.
    - If a CSS-only fix exists that works in WebKit (for example `will-change: transform` or `transform: translateZ(0)` on the sticky cells), prefer it, but only when you can explain why it works. Keep the change small either way.
    - Check the dish stats page too, and the month labels and separator cell, which are also sticky.
    - Add or update a bUnit test where it makes sense (for example an extra JS call). Don't add a test that only checks CSS.
    - _Requirements: 3.6_

- [x] 6. Verify the RTL fix (superseded by tasks 8 to 11)
  - Read `testing-conventions.md` first. Read `screenshot-comparison.md` before changing `StatsActions.cs`.
  - [x] 6.1 Adapt the end-to-end tests to RTL scroll coordinates
    - `TimelineScrollJumpTests`: wait for the initial position with `scrollWidth > clientWidth` and a stable width; reach the left edge with `scrollLeft = -(scrollWidth - clientWidth)`.
    - `DishStatsTimelinePreservationTests`: same changes; the distance from the right edge becomes `-scrollLeft`.
    - `Happie.E2ETests/Screenshots/StatsActions.cs`: wait for `scrollWidth > clientWidth` instead of `scrollLeft > 0`.
    - Keep the 1 px assertion on the column x position. Change tests only where they rely on LTR `scrollLeft` semantics.
    - Add the sticky label column and ascending day order checks from `design.md`.
    - _Requirements: 2.1, 2.2, 3.1, 3.2, 3.5_
  - [x] 6.2 Run the tests (superseded by tasks 8 to 11, not run)
    - Run `TimelineScrollJumpTests` and `DishStatsTimelinePreservationTests`, the bUnit `TimelineChartTests`, and the full `Happie.Web.Tests`. Follow the Azurite rules in `testing-conventions.md` for the end-to-end run.
    - Run `git diff --check main` and re-read the changed files for blank lines between members and CRLF.
    - Produce the screenshots according to the mode chosen in task 5 and hand over the full path of the `index.html`.
    - _Requirements: 2.1, 2.2, 2.3, 3.1, 3.2, 3.3, 3.4, 3.5_

- [x] 7. Checkpoint: iPhone test (superseded by task 10)
  - The iPhone test of the RTL container confirmed that the jump is gone, but the sticky labels disappear after load (see `design.md`). Replaced by task 10.

- [x] 8. Replace the RTL container with a fixed-width placeholder
  - Background: see `design.md` (Fix Implementation and Rejected: RTL scroll container). Read `screenshot-comparison.md` first; the placeholder changes how the chart looks. The mode was chosen in task 5; ask again only if it no longer applies.
  - [x] 8.1 Update `Happie.Web/Components/TimelineChart.razor.css`
    - Read `ui-conventions.md` first.
    - Remove `direction: rtl` from `.timeline-chart__scroll` and `direction: ltr` from `.timeline-chart__grid`.
    - Add `.timeline-chart__placeholder` (no shrink, inline width) with faint 18 px day lines from a `repeating-linear-gradient` using existing CSS color variables, for light and dark theme.
    - _Requirements: 2.1, 2.2, 3.4, 3.6_
  - [x] 8.2 Update `Happie.Web/Components/TimelineChart.razor`
    - Read `ui-conventions.md`, `loading-strategy.md` (if the placeholder touches loading states), and the coding conventions first (braces, comments, one blank line between members, CRLF; file tools only, no shell rewrites).
    - Add parameter `FloorDate` (`DateOnly?`).
    - Render one placeholder block in the month row, the day row, and every data row when `FloorDate < StartDate`, right after the sticky label and separator cells. Width = `(StartDate - FloorDate in days) * CellWidth`. No placeholder when `FloorDate` is null or `>= StartDate`.
    - Month labels for the placeholder range only if the existing logic is simple to reuse. Otherwise leave the month row placeholder blank and note it.
    - Remove the `refreshSticky` call. Keep `_isLoadingMore` reset in a `finally` block.
    - _Requirements: 2.1, 2.2, 2.3, 3.3, 3.6_
  - [x] 8.3 Update `happie.timelineChart` in `Happie.Web/wwwroot/index.html`
    - Read `ui-conventions.md` first.
    - `init`: restore the one-time scroll to the right edge (`scrollLeft = scrollWidth`).
    - Remove `refreshSticky`, its listeners and flags, and the RTL distance formula.
    - Read the placeholder width from the DOM (`.timeline-chart__placeholder` in the header, `offsetWidth`, 0 when missing).
    - Notify .NET when `scrollLeft <= placeholderWidth + 540`, with the existing gate.
    - Re-check once after a load completes and the gate is released, so a chained load can start without a scroll event. Do not start a load before the previous month has rendered.
    - _Requirements: 2.3, 3.1, 3.2, 3.3_
  - [x] 8.4 Pass `FloorDate` from both stats pages
    - Read `ui-conventions.md` and `domain-rules.md` first.
    - In `HousemateStatsPage.razor` and `DishStatsPage.razor` add `FloorDate="_timelineFloor"` to `TimelineChart`. Do not change how many months load at once and do not change the API.
    - _Requirements: 3.3, 3.5_
  - [x] 8.5 Update `Happie.Web.Tests/Components/TimelineChartTests.cs`
    - Read `testing-conventions.md`, `bunit-testing.md`, and the coding conventions first.
    - Add tests: placeholder width equals days * 18 when `FloorDate < StartDate`; no placeholder when `FloorDate` is null; total content width stays constant when `StartDate` moves earlier.
    - Remove the `refreshSticky` test. Keep the preservation tests.
    - _Requirements: 2.1, 2.3, 3.1, 3.2, 3.3_

- [x] 9. Verify the placeholder fix
  - Read `testing-conventions.md` first. Read `screenshot-comparison.md` before changing `StatsActions.cs`.
  - [x] 9.1 Adapt the end-to-end tests back to LTR coordinates
    - `TimelineScrollJumpTests`, `DishStatsTimelinePreservationTests`, and `Happie.E2ETests/Screenshots/StatsActions.cs`: use LTR `scrollLeft` again (initial position `scrollLeft > 0`, distance from the right edge `scrollWidth - clientWidth - scrollLeft`) and reach the load trigger at `scrollLeft` within 540 px of the placeholder end.
    - Keep the 1 px column assertion, the sticky label column check, and the ascending day order check.
    - Add a check that the label column is visible right after load, without scrolling.
    - _Requirements: 2.1, 2.2, 3.1, 3.2, 3.5, 3.6_
  - [x] 9.2 Run the unit tests and the diff check
    - Run the bUnit `TimelineChartTests` and the full `Happie.Web.Tests`.
    - Run `git diff --check main` and re-read the changed files for blank lines between members and CRLF.
    - _Requirements: 2.1, 2.2, 2.3, 3.1, 3.2, 3.3, 3.4, 3.5_

- [x] 10. Checkpoint: iPhone test
  - Ask the user to test on the iPhone over LAN. Restart the frontend dev server on port 5195 first to pick up the changes.
  - Check: the labels are visible right after load, a fling to the left continues smoothly through a month load, and the chart starts at the most recent dates.
  - Ask the user if questions arise.
  - _Requirements: 2.1, 2.3, 3.1, 3.6_

- [x] 11. Run the end-to-end tests and prepare the commit
  - The end-to-end tests cannot run while LAN mode is active (the dev servers reuse the ports and point the API to the LAN IP). Run this after task 10, when LAN mode is off.
  - Run `TimelineScrollJumpTests` and `DishStatsTimelinePreservationTests`. Follow the Azurite rules in `testing-conventions.md`.
  - Produce the screenshots according to the chosen mode and hand over the full path of the `index.html`.
  - Read `release-notes.md` before committing to or merging into `main`.
  - _Requirements: 2.1, 2.2, 2.3, 3.1, 3.2, 3.5, 3.6_

## Notes

- Tasks 1 to 4 are history (scroll compensation, rejected by the iPhone test). Tasks 5 to 7 are history too (RTL container, rejected because of the iOS sticky bug). Tasks 8 to 11 replace them.
- Execution order: 8, 9, 10, 11. Task 11 comes last because of LAN mode.

- Tasks run in order. The exploration test (task 1) and preservation tests (task 2) are written before the fix.
- If the exploration test shows a different root cause than `design.md` describes, update `design.md` before task 3.
