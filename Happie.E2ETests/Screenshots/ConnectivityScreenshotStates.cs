namespace Happie.E2ETests.Screenshots;

/// <summary>The drivers of the OfflineBanner, SyncToast and LoadingIndicator states.</summary>
public static class ConnectivityScreenshotStates
{
    private const string AttendanceRequestPattern = "days/[^/]+/attendance/[^/]+";

    public static IReadOnlyDictionary<string, Func<ScreenshotSession, Task>> Drivers { get; } = new Dictionary<string, Func<ScreenshotSession, Task>>
    {
        ["offline-banner-visible"] = ReachOfflineBannerAsync,
        ["sync-toast-visible"] = ReachSyncToastAsync,
        ["loading-indicator-visible"] = ReachLoadingIndicatorAsync,
        ["day-plan-no-data-offline"] = ReachDayPlanNoDataOfflineAsync,
    };

    // The app has loaded without ever opening a day plan, so there is nothing in the cache. The day plan opens through the navigation, which needs no network.
    private static async Task ReachDayPlanNoDataOfflineAsync(ScreenshotSession session)
    {
        await session.Page.GotoAsync("/push-help");
        await session.Page.Locator(".push-help__title").WaitForAsync();
        await session.Page.Context.SetOfflineAsync(true);
        await session.Page.Locator(".offline-banner").WaitForAsync();

        await session.Page.Locator("a[href^='/day/'], button[aria-label='On the menu'] >> visible=true").First.ClickAsync();
        await session.Page.GetByText("No data available. Visit this page first while online.").WaitForAsync();
    }

    private static async Task ReachOfflineBannerAsync(ScreenshotSession session)
    {
        await session.GotoDayPlanAsync();
        await session.Page.Context.SetOfflineAsync(true);
        await session.Page.Locator(".offline-banner").WaitForAsync();
    }

    // An attendance change made offline is replayed after the connection returns. The API answers with a conflict, so the app shows a toast.
    private static async Task ReachSyncToastAsync(ScreenshotSession session)
    {
        await QueueOfflineChangeAsync(session);
        await ScreenshotRoutes.RespondAsync(session.Page, "PUT", AttendanceRequestPattern, 409);
        await session.Page.Context.SetOfflineAsync(false);

        // The replay starts a few seconds after the connection returns.
        await session.Page.Locator(".sync-toast").WaitForAsync(new() { Timeout = 30_000 });
    }

    // The indicator shows while the queued change is replayed, so the capture holds the replayed request.
    private static async Task ReachLoadingIndicatorAsync(ScreenshotSession session)
    {
        await QueueOfflineChangeAsync(session);

        var release = await ScreenshotRoutes.HoldAsync(session.Page, "PUT", AttendanceRequestPattern);
        session.RunAfterCapture(() =>
        {
            release.TrySetResult();
            return Task.CompletedTask;
        });

        await session.Page.Context.SetOfflineAsync(false);

        // The sidebar and the mobile header both render an indicator, and only one of them is visible.
        await session.Page.Locator(".loading-indicator >> visible=true").First.WaitForAsync(new() { Timeout = 30_000 });
    }

    // The app sometimes still counts as online right after the browser goes offline, so the change is sent and fails. Then the page is opened again.
    private static async Task QueueOfflineChangeAsync(ScreenshotSession session)
    {
        const int maximumAttempts = 3;

        for (var attempt = 1; attempt <= maximumAttempts; attempt++)
        {
            await session.Page.Context.SetOfflineAsync(false);
            await session.GotoDayPlanAsync();
            await session.Page.Context.SetOfflineAsync(true);
            await session.Page.Locator(".offline-banner").WaitForAsync();

            var row = DayPlanActions.GetAttendanceRow(session, "Alice");
            await DayPlanActions.ExpandRowAsync(row);
            await row.Locator("button[aria-label='Eating in']").ClickAsync();

            var pressed = row.Locator("button[aria-label='Eating in'][aria-pressed='true']");
            await pressed.WaitForAsync();

            // A failed save shows its toast shortly after the optimistic update.
            await session.Page.WaitForTimeoutAsync(1500);
            if (await session.InActivePanel(".attendance-section__toast").CountAsync() == 0)
                return;
        }

        throw new InvalidOperationException($"The offline change could not be queued in {maximumAttempts} attempts.");
    }
}
