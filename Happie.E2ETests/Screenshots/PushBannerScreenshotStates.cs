namespace Happie.E2ETests.Screenshots;

/// <summary>The drivers of the banners that the layout shows above every page when the notification permission is not granted.</summary>
public static class PushBannerScreenshotStates
{
    public static IReadOnlyDictionary<string, Func<ScreenshotSession, Task>> Drivers { get; } = new Dictionary<string, Func<ScreenshotSession, Task>>
    {
        ["push-enable-banner"] = ReachEnableBannerAsync,
        ["push-denied-banner"] = ReachDeniedBannerAsync,
    };

    private static async Task ReachEnableBannerAsync(ScreenshotSession session)
    {
        await SetPermissionAsync(session, "default");
        await session.GotoDayPlanAsync();
        await session.Page.Locator(".push-enable-banner").WaitForAsync();
    }

    private static async Task ReachDeniedBannerAsync(ScreenshotSession session)
    {
        await SetPermissionAsync(session, "denied");
        await session.GotoDayPlanAsync();
        await session.Page.Locator(".push-denied-banner").WaitForAsync();
    }

    // The browser decides the permission, and a headless browser answers differently per run. A script that runs before the app starts fixes the answer.
    // The capture sets "denied" for every state and reads window.__happiePermission first, so this answer wins in whichever order the scripts run.
    private static Task SetPermissionAsync(ScreenshotSession session, string permission) =>
        session.Page.AddInitScriptAsync(
            $"window.__happiePermission = '{permission}'; Object.defineProperty(Notification, 'permission', {{ get: () => '{permission}', configurable: true }});");
}
