namespace Happie.E2ETests.Screenshots;

/// <summary>Thrown by a state driver when the app does not have the state, which is only allowed for optional manifest entries.</summary>
public sealed class ScreenshotStateUnavailableException : Exception
{
    public ScreenshotStateUnavailableException(string message) : base(message)
    {
    }
}
