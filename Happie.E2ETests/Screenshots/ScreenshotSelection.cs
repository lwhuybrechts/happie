namespace Happie.E2ETests.Screenshots;

/// <summary>How a capture mode decides which states it shows. The registry only declares the kind; the capture and the index script apply it.</summary>
public enum ScreenshotSelection
{
    /// <summary>The states listed in the manifest file of the mode (full, design).</summary>
    FromManifest,

    /// <summary>The states named by the ids or id prefixes in HAPPIE_SCREENSHOT_STATES, selected from the full manifest.</summary>
    FromStateIds,
}
