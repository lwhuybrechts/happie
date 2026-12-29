using Happie.Shared.Contracts;

namespace Happie.Api.Authorization;

/// <summary>
/// Pure access decisions for the days a guest session may read. A guest sees the earliest guest
/// date and later, and earlier days only when the guest attends them.
/// </summary>
public static class GuestDayAccess
{
    /// <summary>Returns true when a guest session may read the day plan of <paramref name="date"/>.</summary>
    public static bool CanView(DateOnly date, DateOnly earliestDate, bool guestAttends) =>
        date >= earliestDate || guestAttends;

    /// <summary>
    /// Returns the calendar days a guest session may see, in the original order: days on or after
    /// <paramref name="earliestDate"/> and earlier days in <paramref name="attendedDates"/>.
    /// </summary>
    public static IReadOnlyList<CalendarDayDto> FilterCalendarDays(
        IReadOnlyList<CalendarDayDto> days,
        DateOnly earliestDate,
        IReadOnlySet<DateOnly> attendedDates) =>
        days.Where(x => x.Date >= earliestDate || attendedDates.Contains(x.Date)).ToList();
}
