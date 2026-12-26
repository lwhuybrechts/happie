namespace Happie.E2ETests.Screenshots;

/// <summary>The drivers of the PushHelpPage states.</summary>
public static class PushHelpScreenshotStates
{
    public static IReadOnlyDictionary<string, Func<ScreenshotSession, Task>> Drivers { get; } = new Dictionary<string, Func<ScreenshotSession, Task>>
    {
        ["push-help-default"] = ReachDefaultAsync,
        ["push-help-nl"] = ReachDutchAsync,
    };

    // The Dutch texts are longer than the English ones. The language is stored in the browser, so the page is loaded again after it changes.
    private static async Task ReachDutchAsync(ScreenshotSession session)
    {
        await ReachDefaultAsync(session);
        await session.Page.EvaluateAsync("sessionStorage.setItem('keepLocale', '1'); localStorage.setItem('locale', 'nl');");
        await session.Page.ReloadAsync();
        await session.Page.Locator(".push-help__title").WaitForAsync();
    }

    private static async Task ReachDefaultAsync(ScreenshotSession session)
    {
        await session.Page.GotoAsync("/push-help");
        await session.Page.Locator(".push-help__title").WaitForAsync();
    }
}
