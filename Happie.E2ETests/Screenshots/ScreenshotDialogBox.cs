namespace Happie.E2ETests.Screenshots;

/// <summary>The box of the open dialog in device pixels, written next to the screenshot so the index can compare the dialog alone.</summary>
/// <param name="X">The left edge.</param>
/// <param name="Y">The top edge.</param>
/// <param name="Width">The width.</param>
/// <param name="Height">The height.</param>
public sealed record ScreenshotDialogBox(int X, int Y, int Width, int Height);
