using System.Text.Json;

namespace Happie.E2ETests.Screenshots;

/// <summary>Reads the list of states of a capture mode from its manifest file, so every set of the mode captures the same states.</summary>
public static class ScreenshotManifest
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    /// <summary>Loads the manifest entries of the mode in file order.</summary>
    public static IReadOnlyList<ScreenshotManifestEntry> Load(ScreenshotMode mode)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Screenshots", mode.ManifestFileName);

        if (!File.Exists(path))
            throw new InvalidOperationException($"The screenshot manifest '{path}' of mode '{mode.Name}' is missing.");

        var entries = JsonSerializer.Deserialize<List<ScreenshotManifestEntry>>(File.ReadAllText(path), JsonOptions)
            ?? throw new InvalidOperationException($"The screenshot manifest of mode '{mode.Name}' is empty.");

        var duplicate = entries.GroupBy(x => x.Id).FirstOrDefault(x => x.Count() > 1);
        if (duplicate is not null)
            throw new InvalidOperationException($"The screenshot manifest of mode '{mode.Name}' lists '{duplicate.Key}' more than once.");

        return entries;
    }
}
