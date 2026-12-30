# Design Document

## Overview

Guest sessions are limited to the earliest guest date (originally yesterday in UTC; now today in the household time zone, see `GuestSessionGuard.GetEarliestGuestDate` and `HouseholdClock`) and later. This feature separates reading from writing for a guest:

- **Reading** a day plan or calendar day before the earliest guest date is allowed when the guest has an attendance record on that date that counts as attending (`AttendanceRecord.IsGuestAttending`).
- **Writing** to a day before the earliest guest date stays forbidden for guests, whether or not they attended.
- **Housemates** are untouched. They can already read every date and add guests to any date, so no housemate code path changes.

Key decisions:

1. **Visibility is derived from the attendance record**, not from a new stored flag. A guest sees a past day exactly while an attendance record that counts as attending exists, so removing the guest from the day (Requirement 5.3) revokes access with no extra work.
2. **The existing `GuestSessionGuard.CheckDate` stays the write guard.** Every write endpoint already calls it and keeps its 403 for past dates. Reads get a new guard, so a missed endpoint can only stay stricter, not looser.
3. **Guests cannot retroactively add themselves**, because `PostDayGuest` already uses `CheckDate`. No code change is needed there. A regression test pins that behavior, because it now protects the history boundary.
4. **The calendar response is filtered on the server.** For guests the API omits past days the guest did not attend, so unattended past days never leave the server.
5. **The web client relies on the API.** It stops clamping guest navigation to today and treats a 403 for a past day as "not available".

## Architecture

```mermaid
flowchart TD
    Guest[Guest session] --> Get[GET days/date]
    Guest --> Cal[GET days from..to]
    Guest --> Write[PUT/POST/DELETE days/...]
    Get --> ViewGuard[GuestSessionGuard.CheckViewAsync]
    ViewGuard -->|date >= earliest| Allow[Return day plan]
    ViewGuard -->|date < earliest| Repo[(IAttendanceRepository.GetAsync)]
    Repo -->|IsGuestAttending| Allow
    Repo -->|otherwise| Deny[403 FORBIDDEN]
    Cal --> Filter[GuestDayAccess.FilterCalendarDays]
    Filter --> Range[(IAttendanceRepository.GetByDateRangeAsync)]
    Write --> DateGuard[GuestSessionGuard.CheckDate]
    DateGuard -->|date < earliest| Deny
    DateGuard -->|date >= earliest| Existing[Existing checks]
```

## Components and Interfaces

### `GuestDayAccess` (new, `Happie.Api/Authorization/`)

A static class holding the two pure decisions, so they can be property tested without Azure Functions types.

```csharp
public static class GuestDayAccess
{
    // True when a guest session may read the day plan of the date.
    public static bool CanView(DateOnly date, DateOnly earliestDate, bool guestAttends) =>
        date >= earliestDate || guestAttends;

    // Returns the calendar days a guest session may see.
    public static IReadOnlyList<CalendarDayDto> FilterCalendarDays(
        IReadOnlyList<CalendarDayDto> days, DateOnly earliestDate, IReadOnlySet<DateOnly> attendedDates) =>
        days.Where(x => x.Date >= earliestDate || attendedDates.Contains(x.Date)).ToList();
}
```

### `GuestSessionGuard` (changed)

Add one method. Existing methods keep their behavior.

```csharp
// Returns null for non-guest sessions, for dates on or after earliestDate, and for past dates the
// guest attends. Returns the 403 result otherwise.
public static async Task<IActionResult?> CheckViewAsync(
    FunctionContext context, DateOnly date, DateOnly earliestDate,
    IAttendanceRepository attendanceRepository, Guid householdId, CancellationToken cancellationToken)
```

Only a past date triggers a repository read, so today and later add no storage call. The guest ID is the pinned person ID in `FunctionContextKeys.HousemateId`.

`CheckDate` and `PastDateForbidden` are unchanged. `ClampRangeStart` is no longer used by the calendar and is removed when no other caller remains (checked with a search during implementation). The 403 message of `PastDateForbidden` changes to "Guests can only access today, upcoming days, and days they attended." for read checks. The write message stays "Guests can only access today and upcoming days." and is renamed per its use.

### `DaysFunction` (changed)

| Function | Change |
|---|---|
| `GetDayPlan` | Replace `CheckDate` with `CheckViewAsync`. |
| `GetCalendar` | Remove the range clamp. For guests, load the guest's attended dates in `[from, to]` through `IAttendanceRepository.GetByDateRangeAsync`, filter the days with `GuestDayAccess.FilterCalendarDays`, and return 403 when the filtered list is empty. |
| Every guest-accessible write (`PutComment`, `PostDayGuest`, `DeleteDayGuest`, `PutGuestChefStatus`, `PutGuestStatus`, `DeleteComment`) | No change. They keep `CheckDate` followed by `CheckSelf`. |

The attended dates come from records with `HousemateId` equal to the pinned person ID and `IsGuestAttending`. The range query already exists and is bounded by the calendar month, so no new repository method is needed.

### `PushFunction.NudgeAsync` (changed)

Requirement 4.3 needs a nudge for a past day to be refused for guests. Today the function has no date guard. Add `GuestSessionGuard.CheckDate(context, parsedDate, earliestDate)` before sending. The earliest-date helper currently sits private in `DaysFunction`; move it to `GuestSessionGuard.GetEarliestGuestDate()` so both functions share it.

### Web client

| Component | Change |
|---|---|
| `DayPlanPage` | `EarliestDate` no longer clamps guests. A guest opening a past date that the API answers with 403 is redirected to today. The previous-day neighbor fetch for a guest treats 403 as "unavailable" and sets `PreviousDisabled`. For a past day, guests get read-only mode: the controls from Requirement 4.2 are hidden. |
| `CalendarPage` / `CalendarGrid` | Remove the guest month clamp and `EarliestVisibleDate` for guests. Show indicators only for returned days. Past days a guest cannot see have no indicator and are not tappable. |
| `AttendanceSection`, `DishPanel`, `CommentEditor`, nudge button | Receive a read-only flag when `IsGuestSession` is true and the date is before today. Existing `IsGuestSession` disabling stays. |

"Before today" on the client uses the local date. The API uses yesterday in UTC as the boundary, so the client treats a past day the API still lets a guest edit (the one-day grace) as read-only. This is stricter and matches Requirement 4.2.

## Data Models

No storage or contract changes. `CalendarResponse` keeps its shape. A guest response can contain fewer days than the requested range.

## Error Handling

| Situation | Result |
|---|---|
| Guest reads past day without attendance | 403 `FORBIDDEN` |
| Guest calendar range with no visible day | 403 `FORBIDDEN` |
| Guest writes to past day, attended or not | 403 `FORBIDDEN` |
| Guest nudges for past day | 403 `FORBIDDEN` |
| Housemate, any request | Unchanged |

The client redirects to today on a 403 for a requested past day and does not show an error banner for it.

## Testing Strategy

Property-based tests use FsCheck with at least 100 iterations per property, in `Happie.Api.Tests/Authorization/`. Each carries the tag `Feature: guest-past-day-access, Property N: ...`.

Example and integration tests (xUnit):

- `DaysFunction.GetDayPlan` for guest on an attended past day (200), an unattended past day (403), today (200). Covers 1.1 to 1.3.
- `GetCalendar` for guest with a range with no visible day (403, edge case 2.3) and a mixed range.
- `PostDayGuest` by a guest for a past date returns 403, by a housemate returns 204 (3.1, 3.2). Housemate-added guest then reads the day (3.4).
- `PostNudge` by a guest for a past date returns 403 (4.3).
- `DeleteDayGuest` by a housemate on a past day, then guest read returns 403 (5.2, 5.3).
- bUnit tests for `DayPlanPage` redirect on 403 (1.5), read-only controls on a past day (4.2), `CalendarPage` indicators and tap navigation (2.4, 2.5), and shown past day (1.4).

## Correctness Properties

### Property 1: Guest day visibility

*For any* date, earliest guest date, and guest attendance state, and for a guest session, `CanView` returns true exactly when the date is on or after the earliest guest date or the guest attends that date. *For any* non-guest session the guard passes.

**Validates: Requirements 1.1, 1.2, 1.3, 5.1**

### Property 2: Guest calendar filtering

*For any* list of calendar days, earliest guest date, and set of attended dates, `FilterCalendarDays` returns exactly the days whose date is on or after the earliest guest date or in the attended set, preserves their order, and does not alter their colors.

**Validates: Requirements 2.1, 2.2**

### Property 3: Guest write guard ignores attendance

*For any* date and earliest guest date, and for a guest session, `CheckDate` returns a 403 result exactly when the date is before the earliest guest date, whatever the guest's attendance. For a non-guest session it returns null.

**Validates: Requirements 3.1, 3.3, 4.1**
