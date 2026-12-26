namespace Happie.E2ETests.Screenshots;

/// <summary>The drivers of the NotFound page states.</summary>
public static class NotFoundScreenshotStates
{
    public static IReadOnlyDictionary<string, Func<ScreenshotSession, Task>> Drivers { get; } = new Dictionary<string, Func<ScreenshotSession, Task>>
    {
        ["not-found-default"] = ReachDefaultAsync,
    };

    // An address that no page handles shows the same page as the /not-found route.
    private static async Task ReachDefaultAsync(ScreenshotSession session)
    {
        await session.Page.GotoAsync("/does-not-exist");
        await session.Page.GetByText("Sorry, the content you are looking for does not exist.").WaitForAsync();
    }
}
