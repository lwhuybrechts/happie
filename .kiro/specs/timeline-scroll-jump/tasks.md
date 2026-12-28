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

## Notes

- Tasks run in order. The exploration test (task 1) and preservation tests (task 2) are written before the fix.
- If the exploration test shows a different root cause than `design.md` describes, update `design.md` before task 3.
