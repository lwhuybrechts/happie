namespace Happie.E2ETests.Screenshots;

/// <summary>
/// The registry of capture modes. A new mode is one entry in <see cref="All"/>, plus a manifest file when the mode selects <see cref="ScreenshotSelection.FromManifest"/>; the capture logic does not change.
/// Every mode lists a subset of the states of the full manifest. tools/screenshots/New-ScreenshotIndex.ps1 reads the entries of this file (name, selection and manifest file name),
/// so keep each entry on one line in the form new("name", ScreenshotSelection.Kind, "manifest file", "description").
/// </summary>
public static class ScreenshotModes
{
    /// <summary>Every state, listed in screenshot-manifest.json.</summary>
    public static readonly ScreenshotMode Full = new("full", ScreenshotSelection.FromManifest, "screenshot-manifest.json", "Every state of every page, modal and component.");

    /// <summary>One representative state per distinct look, listed in screenshot-manifest.design.json.</summary>
    public static readonly ScreenshotMode Design = new("design", ScreenshotSelection.FromManifest, "screenshot-manifest.design.json", "Only the states that look different from each other, to review the design.");

    /// <summary>Captures only the states named in HAPPIE_SCREENSHOT_STATES, selected from the full manifest, to verify a change quickly.</summary>
    public static readonly ScreenshotMode Focused = new("focused", ScreenshotSelection.FromStateIds, "screenshot-manifest.json", "Only the states named in HAPPIE_SCREENSHOT_STATES, to verify one or a few states quickly.");

    /// <summary>Every available mode.</summary>
    public static readonly IReadOnlyList<ScreenshotMode> All = [Full, Design, Focused];

    /// <summary>Finds a mode by name, ignoring case. Throws a message that lists the available modes when the name is unknown.</summary>
    public static ScreenshotMode Find(string? name)
    {
        var mode = All.FirstOrDefault(x => x.Name.Equals(name?.Trim(), StringComparison.OrdinalIgnoreCase));

        return mode ?? throw new InvalidOperationException($"Set the environment variable {ScreenshotSettings.ModeVariable} to a capture mode, but it is '{name}'. Available modes: {Describe()}");
    }

    /// <summary>Lists the available modes with their descriptions.</summary>
    public static string Describe() => string.Join("; ", All.Select(x => $"{x.Name} ({x.Description})"));
}
