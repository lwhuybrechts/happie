using Happie.E2ETests.Infrastructure;
using Microsoft.Playwright;

namespace Happie.E2ETests.Screenshots;

/// <summary>The drivers of the push notification views inside the Settings dialog.</summary>
public static class PushSettingsScreenshotStates
{
    // The endpoint that the stubbed browser reports for an enabled device.
    private const string FakeEndpoint = "https://push.example.test/screenshot-endpoint";

    public static IReadOnlyDictionary<string, Func<ScreenshotSession, Task>> Drivers { get; } = new Dictionary<string, Func<ScreenshotSession, Task>>
    {
        ["push-settings-menu"] = ReachMenuAsync,
        ["push-settings-device-not-enabled"] = ReachDeviceNotEnabledAsync,
        ["push-settings-device-enabled"] = ReachDeviceEnabledAsync,
        ["push-settings-device-denied"] = ReachDeviceDeniedAsync,
        ["push-settings-device-unsupported"] = ReachDeviceUnsupportedAsync,
        ["push-settings-device-offline"] = ReachDeviceOfflineAsync,
        ["push-settings-types-enabled"] = ReachTypesEnabledAsync,
        ["push-settings-types-not-enabled-hint"] = ReachTypesNotEnabledAsync,
        ["push-settings-types-type-off"] = ReachTypesTypeOffAsync,
        ["push-settings-types-offline"] = ReachTypesOfflineAsync,
    };

    // Attendance is turned off and Chef uses the future scope.
    private const string TypeOffPreferences =
        """{"types":[{"type":0,"enabled":true},{"type":1,"enabled":true},{"type":2,"enabled":false,"dateScope":0},{"type":3,"enabled":true,"dateScope":0},{"type":4,"enabled":true,"dateScope":0},{"type":5,"enabled":true,"dateScope":0},{"type":6,"enabled":true,"dateScope":1},{"type":7,"enabled":true,"dateScope":0}]}""";
    private static async Task ReachMenuAsync(ScreenshotSession session)
    {
        await StubBrowserAsync(session, "default", hasSubscription: false);
        await OpenPushMenuAsync(session);
    }

    private static async Task ReachDeviceNotEnabledAsync(ScreenshotSession session)
    {
        await StubBrowserAsync(session, "default", hasSubscription: false);
        await OpenDeviceViewAsync(session);
        await session.Page.Locator(".push-settings__action").WaitForAsync();
    }

    private static async Task ReachDeviceEnabledAsync(ScreenshotSession session)
    {
        await StubBrowserAsync(session, "granted", hasSubscription: true);
        await OpenDeviceViewAsync(session);
        await session.Page.Locator(".push-settings__action").WaitForAsync();
    }

    private static async Task ReachDeviceDeniedAsync(ScreenshotSession session)
    {
        await StubBrowserAsync(session, "denied", hasSubscription: false);
        await OpenDeviceViewAsync(session);
        await session.Page.Locator(".push-settings__link").WaitForAsync();
    }

    private static async Task ReachDeviceUnsupportedAsync(ScreenshotSession session)
    {
        await StubBrowserAsync(session, "unsupported", hasSubscription: false);
        await OpenDeviceViewAsync(session);
        await session.Page.Locator(".push-settings__link").WaitForAsync();
    }

    // The view opens online. Going offline then shows the notice and disables the action.
    private static async Task ReachDeviceOfflineAsync(ScreenshotSession session)
    {
        await ReachDeviceEnabledAsync(session);
        await session.Page.Context.SetOfflineAsync(true);
        await session.Page.Locator(".push-settings__notice").WaitForAsync();
    }

    private static async Task ReachTypesEnabledAsync(ScreenshotSession session)
    {
        await StubBrowserAsync(session, "granted", hasSubscription: true);
        await OpenTypesViewAsync(session);
        await WaitForTypesAsync(session);
    }

    private static async Task ReachTypesNotEnabledAsync(ScreenshotSession session)
    {
        await StubBrowserAsync(session, "default", hasSubscription: false);
        await OpenTypesViewAsync(session);
        await WaitForTypesAsync(session);
        await session.Page.Locator(".push-settings__warning").WaitForAsync();
    }

    // The answer of the preferences request is replaced, so the saved data of the household stays untouched.
    private static async Task ReachTypesTypeOffAsync(ScreenshotSession session)
    {
        await session.Page.RouteAsync("**/api/push/preferences", route =>
        {
            if (route.Request.Method != "GET")
                return route.ContinueAsync();

            return route.FulfillAsync(new RouteFulfillOptions
            {
                Status = 200,
                ContentType = "application/json",
                Body = TypeOffPreferences,
            });
        });

        await StubBrowserAsync(session, "granted", hasSubscription: true);
        await OpenTypesViewAsync(session);
        await WaitForTypesAsync(session);
    }
    // The view opens online, so the preferences are loaded. Going offline then shows the notice and disables the controls.
    private static async Task ReachTypesOfflineAsync(ScreenshotSession session)
    {
        await ReachTypesEnabledAsync(session);
        await session.Page.Context.SetOfflineAsync(true);
        await session.Page.Locator(".push-settings__notice").WaitForAsync();
    }
    // A headless browser has no push service, so a script that runs before the app starts fixes the answers of the interop functions.
    // The functions are defined by index.html after the init script runs, so the override waits for DOMContentLoaded, which comes before the app starts.
    private static Task StubBrowserAsync(ScreenshotSession session, string permission, bool hasSubscription)
    {
        var endpoint = hasSubscription ? $"'{FakeEndpoint}'" : "null";

        return session.Page.AddInitScriptAsync(
            $$"""
            window.__happiePermission = '{{permission}}';
            document.addEventListener('DOMContentLoaded', () => {
                happie.getPushPermissionState = () => '{{permission}}';
                happie.getPushEndpoint = async () => {{endpoint}};
                happie.subscribePush = async () => null;
                happie.unsubscribePush = async () => null;
            });
            """);
    }

    // Every push state opens the same day (the empty day of the fixed clock date), so the page behind the dialog does not depend on the state's position in the manifest.
    private static async Task OpenPushMenuAsync(ScreenshotSession session)
    {
        await ModalScenarios.GotoDayPlanAsync(session.Page, $"/day/{ScreenshotDates.Today:yyyy-MM-dd}");
        await session.WaitForPushBannerAsync();
        await ModalScreenshotStates.OpenSettingsDialogAsync(session);
        await session.Page.Locator(".settings-modal__entry").ClickAsync();
        await session.Page.Locator(".settings-modal__entry--push-device").WaitForAsync();
    }

    private static async Task OpenDeviceViewAsync(ScreenshotSession session)
    {
        await OpenPushMenuAsync(session);
        await session.Page.Locator(".settings-modal__entry--push-device").ClickAsync();
        await session.Page.Locator(".push-settings__status-text").WaitForAsync();
    }

    private static async Task OpenTypesViewAsync(ScreenshotSession session)
    {
        await OpenPushMenuAsync(session);
        await session.Page.Locator(".settings-modal__entry--push-types").ClickAsync();
    }
    // The type rows show after the preferences are loaded from the API.
    private static async Task WaitForTypesAsync(ScreenshotSession session)
    {
        await session.Page.Locator(".push-settings__types").WaitForAsync();
    }
}
