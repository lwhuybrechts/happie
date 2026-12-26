namespace Happie.E2ETests.Screenshots;

/// <summary>Applies the state ids of HAPPIE_SCREENSHOT_STATES to the entries of a mode.</summary>
public static class ScreenshotStateSelector
{
    /// <summary>
    /// Keeps the entries whose id starts with one of the prefixes. A mode that selects <see cref="ScreenshotSelection.FromStateIds"/> requires prefixes;
    /// in the other modes the prefixes are optional. Throws a message that lists the available ids when a required list is empty or a list matches nothing.
    /// </summary>
    public static IReadOnlyList<ScreenshotManifestEntry> Select(ScreenshotMode mode, IReadOnlyList<ScreenshotManifestEntry> entries, IReadOnlyList<string> prefixes)
    {
        if (prefixes.Count == 0)
        {
            if (mode.Selection == ScreenshotSelection.FromStateIds)
                throw new InvalidOperationException($"Mode '{mode.Name}' needs {ScreenshotSettings.StatesVariable} with one or more state ids or id prefixes, separated by commas. Available ids: {Describe(entries)}");

            return entries;
        }

        var selected = entries.Where(x => prefixes.Any(prefix => x.Id.StartsWith(prefix, StringComparison.Ordinal))).ToList();

        if (selected.Count == 0)
            throw new InvalidOperationException($"No state id starts with any of '{string.Join(", ", prefixes)}' ({ScreenshotSettings.StatesVariable}) in mode '{mode.Name}'. Available ids: {Describe(entries)}");

        return selected;
    }

    private static string Describe(IReadOnlyList<ScreenshotManifestEntry> entries) => string.Join(", ", entries.Select(x => x.Id));
}
