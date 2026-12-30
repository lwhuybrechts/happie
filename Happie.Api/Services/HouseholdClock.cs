namespace Happie.Api.Services;

/// <summary>Gives the current date as the households see it, so date checks do not flip at midnight UTC.</summary>
public static class HouseholdClock
{
    // Every household lives in the Netherlands, so the Dutch time zone decides which day it is.
    private static readonly TimeZoneInfo HouseholdTimeZone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Amsterdam");

    /// <summary>Returns today's date in the household time zone.</summary>
    public static DateOnly GetToday() => GetToday(DateTimeOffset.UtcNow);

    /// <summary>Returns the date in the household time zone at the given moment.</summary>
    public static DateOnly GetToday(DateTimeOffset moment) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(moment, HouseholdTimeZone).DateTime);
}
