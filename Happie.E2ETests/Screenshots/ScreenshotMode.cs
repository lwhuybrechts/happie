namespace Happie.E2ETests.Screenshots;

/// <summary>A capture mode: a name that is selected with HAPPIE_SCREENSHOT_MODE, how the mode selects its states, and the manifest file the capture reads.</summary>
/// <param name="Name">The value of the mode variable, in lowercase.</param>
/// <param name="Selection">How the mode selects the states it shows.</param>
/// <param name="ManifestFileName">The file name of the manifest the capture reads, next to the other files in the Screenshots folder. A mode that selects by state ids uses the full manifest.</param>
/// <param name="Description">One sentence that tells the user what the mode captures.</param>
public sealed record ScreenshotMode(string Name, ScreenshotSelection Selection, string ManifestFileName, string Description);
