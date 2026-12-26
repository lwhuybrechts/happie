namespace Happie.E2ETests.Screenshots;

/// <summary>A day on which a person cooks in the statistics seed data, with the saved dish that was served, if any.</summary>
/// <param name="Date">The day in the format yyyy-MM-dd.</param>
/// <param name="SavedDishId">The saved dish that is linked to the day, or null when the day has no saved dish.</param>
public sealed record ScreenshotChefDay(string Date, Guid? SavedDishId);
