namespace Happie.E2ETests.Screenshots;

/// <summary>Collects the state drivers of every page group, keyed by the manifest id of the state.</summary>
public static class ScreenshotStateRegistry
{
    private static readonly IReadOnlyDictionary<string, Func<ScreenshotSession, Task>>[] Groups =
    [
        LoginScreenshotStates.Drivers,
        DayPlanScreenshotStates.Drivers,
        ModalScreenshotStates.Drivers,
        CalendarScreenshotStates.Drivers,
        HousematesScreenshotStates.Drivers,
        SavedDishesScreenshotStates.Drivers,
        PushHelpScreenshotStates.Drivers,
        ConnectivityScreenshotStates.Drivers,
        HousemateStatsScreenshotStates.Drivers,
        DishStatsScreenshotStates.Drivers,
        DishDetailsScreenshotStates.Drivers,
        NotFoundScreenshotStates.Drivers,
        StatsChartScreenshotStates.Drivers,
        PushBannerScreenshotStates.Drivers,
        PushSettingsScreenshotStates.Drivers,
        GuestSessionScreenshotStates.Drivers,
        PublicDishesScreenshotStates.Drivers,
    ];

    /// <summary>Every driver by state id.</summary>
    public static IReadOnlyDictionary<string, Func<ScreenshotSession, Task>> Drivers { get; } = Merge();

    /// <summary>Returns a message for every difference between the manifest and the drivers, or an empty list when they match.</summary>
    public static IReadOnlyList<string> FindMismatches(IReadOnlyList<ScreenshotManifestEntry> entries)
    {
        var mismatches = new List<string>();

        mismatches.AddRange(entries
            .Where(x => !Drivers.ContainsKey(x.Id))
            .Select(x => $"The manifest lists '{x.Id}' but no driver reaches it."));

        mismatches.AddRange(Drivers.Keys
            .Where(x => entries.All(entry => entry.Id != x))
            .Select(x => $"A driver reaches '{x}' but the manifest does not list it."));

        return mismatches;
    }

    /// <summary>Returns a message for every manifest entry of a mode without a driver, or an empty list when every entry has one.</summary>
    public static IReadOnlyList<string> FindMissingDrivers(IReadOnlyList<ScreenshotManifestEntry> entries) =>
        entries
            .Where(x => !Drivers.ContainsKey(x.Id))
            .Select(x => $"The manifest lists '{x.Id}' but no driver reaches it.")
            .ToList();

    private static Dictionary<string, Func<ScreenshotSession, Task>> Merge()
    {
        var merged = new Dictionary<string, Func<ScreenshotSession, Task>>();

        foreach (var driver in Groups.SelectMany(x => x))
        {
            if (!merged.TryAdd(driver.Key, driver.Value))
                throw new InvalidOperationException($"Two drivers reach the state '{driver.Key}'.");
        }

        return merged;
    }
}
