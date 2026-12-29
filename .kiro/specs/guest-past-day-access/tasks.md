# Implementation Plan: Guest Past Day Access

## Overview

Backend first (pure access decisions, guard, functions), then the web client, then tests. Each step builds on the previous one. Read `api-conventions.md`, `domain-rules.md`, and `testing-conventions.md` before changing handlers, functions, or tests.

## Tasks

- [x] 1. Add the pure guest access decisions and shared earliest date
  - [x] 1.1 Create `GuestDayAccess` in `Happie.Api/Authorization/` with `CanView` and `FilterCalendarDays`
    - _Requirements: 1.1, 1.2, 1.3, 2.1, 2.2_
  - [x] 1.2 Move `GetEarliestGuestDate` from `DaysFunction` to `GuestSessionGuard` and update callers
    - _Requirements: 1.3, 4.3_
  - [x] 1.3 Add `GuestSessionGuard.CheckViewAsync` that reads the guest attendance record only for past dates and passes for non-guest sessions
    - _Requirements: 1.1, 1.2, 1.3, 5.1_
  - [x] 1.4 Write property test for guest day visibility
    - **Property 1: Guest day visibility**
    - **Validates: Requirements 1.1, 1.2, 1.3, 5.1**
  - [x] 1.5 Write property test for guest calendar filtering
    - **Property 2: Guest calendar filtering**
    - **Validates: Requirements 2.1, 2.2**
  - [x] 1.6 Write property test for the guest write guard
    - **Property 3: Guest write guard ignores attendance**
    - **Validates: Requirements 3.1, 3.3, 4.1**

- [x] 2. Apply the guards in the functions
  - [x] 2.1 Use `CheckViewAsync` in `DaysFunction.GetAsync`
    - _Requirements: 1.1, 1.2, 1.3_
  - [x] 2.2 Replace the range clamp in `DaysFunction.GetCalendarAsync` with attended-date filtering for guests and a 403 when no day is visible; remove `ClampRangeStart` if unused
    - _Requirements: 2.1, 2.2, 2.3_
  - [x] 2.3 Add the `CheckDate` guard to `PushFunction.NudgeAsync`
    - _Requirements: 4.3_
  - [x] 2.4 Update the guard messages and the `Guest-accessible` comments on the changed functions
    - _Requirements: 1.2, 4.1_
  - [x] 2.5 Write function tests for day plan and calendar access by guests
    - Cover attended past day, unattended past day, today, mixed range, and a range with no visible day.
    - _Requirements: 1.1, 1.2, 1.3, 2.1, 2.2, 2.3_
  - [x] 2.6 Write function tests for write protection and housemate behavior
    - Cover guest add, status, chef, comment, and nudge on a past day (403); housemate add on a past day (204); guest read after the housemate add; guest read after the housemate removal.
    - _Requirements: 3.1, 3.2, 3.4, 4.1, 4.3, 5.1, 5.2, 5.3_

- [x] 3. Checkpoint
  - Ensure all tests pass, ask the user if questions arise.

- [x] 4. Update the web client
  - [x] 4.1 In `DayPlanPage`, remove the guest clamp, redirect to today on a 403 for a past date, and disable previous navigation when the neighbor fetch returns 403
    - _Requirements: 1.4, 1.5_
  - [x] 4.2 In `CalendarPage` and `CalendarGrid`, remove the guest month clamp and `EarliestVisibleDate`, and show indicators and taps only for returned days
    - _Requirements: 2.4, 2.5_
  - [x] 4.3 Make the day plan read-only for a guest session on a day before today: hide attendance, chef, comment, dish, dinner time, and nudge controls
    - _Requirements: 4.2_
  - [x] 4.4 Ensure the past-day add-guest action stays available to housemate sessions
    - _Requirements: 3.2_
  - [x] 4.5 Write bUnit tests for the redirect, read-only controls, and calendar indicators and taps
    - _Requirements: 1.4, 1.5, 2.4, 2.5, 4.2_

- [x] 5. Update documentation
  - [x] 5.1 Update guest-attendance Requirements 4.1 and 4.12 in the older spec to point to this spec, and update the `project-context` note on guest access if it mentions past days
    - _Requirements: 1.1, 4.1_

- [x] 6. Final checkpoint
  - Ensure all tests pass, ask the user if questions arise.

## Task Dependency Graph

```json
{
  "waves": [
    { "id": 0, "tasks": ["1.1", "1.2"] },
    { "id": 1, "tasks": ["1.3", "1.4", "1.5"] },
    { "id": 2, "tasks": ["1.6", "2.1", "2.2", "2.3"] },
    { "id": 3, "tasks": ["2.4", "2.5", "2.6"] },
    { "id": 4, "tasks": ["3"] },
    { "id": 5, "tasks": ["4.1", "4.2", "4.3", "4.4"] },
    { "id": 6, "tasks": ["4.5", "5.1"] },
    { "id": 7, "tasks": ["6"] }
  ]
}
```

## Notes

- Tasks marked with `*` are optional tests and can be skipped for a faster first pass.
- Property tests use FsCheck with at least 100 iterations and follow `testing-conventions.md`.
- Write endpoints keep `CheckDate`. Only reads use the new attendance-based check.
- Each task references the requirements it satisfies for traceability.
