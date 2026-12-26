namespace Happie.E2ETests.Screenshots;

/// <summary>
/// The fixed dates of the screenshots. The browser clock is fixed to <see cref="Today"/>, so every set shows the same dates.
/// Each state works on its own day, so states never change the data that another state shows.
/// </summary>
public static class ScreenshotDates
{
    /// <summary>The date the browser clock shows, in every set.</summary>
    public static readonly DateOnly Today = new(2026, 3, 11);

    /// <summary>The first day that a manifest state gets for itself. It lies outside the month of the calendar states.</summary>
    public static readonly DateOnly FirstStateDate = new(2026, 5, 1);

    /// <summary>The days around today with attendance, so the calendar states show colored dots.</summary>
    public static readonly IReadOnlyList<DateOnly> CalendarDotDates =
        [new(2026, 3, 2), new(2026, 3, 3), new(2026, 3, 5), new(2026, 3, 6), new(2026, 3, 9), new(2026, 3, 12), new(2026, 3, 13), new(2026, 3, 17), new(2026, 3, 19), new(2026, 3, 24)];

    /// <summary>The fixed moment of the browser clock, at noon on <see cref="Today"/>.</summary>
    public static DateTimeOffset FixedInstant => new(Today.Year, Today.Month, Today.Day, 12, 0, 0, TimeSpan.Zero);

    /// <summary>The day a manifest state works on, based on its position in the manifest.</summary>
    public static DateOnly ForIndex(int index) => FirstStateDate.AddDays(index);
}
