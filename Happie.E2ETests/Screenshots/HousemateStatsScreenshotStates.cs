using Happie.E2ETests.Infrastructure;

namespace Happie.E2ETests.Screenshots;

/// <summary>
/// The drivers of the HousemateStatsPage states. The page redirects to the housemates page when a request fails, so it has no error state.
/// </summary>
public static class HousemateStatsScreenshotStates
{
    public static IReadOnlyDictionary<string, Func<ScreenshotSession, Task>> Drivers { get; } = new Dictionary<string, Func<ScreenshotSession, Task>>
    {
        ["housemate-stats-populated"] = ReachPopulatedAsync,
        ["housemate-stats-range-empty"] = ReachRangeEmptyAsync,
        ["housemate-stats-empty"] = ReachEmptyAsync,
        ["housemate-stats-loading"] = ReachLoadingAsync,
        ["housemate-stats-guest-person"] = ReachGuestPersonAsync,
    };

    private static Task ReachPopulatedAsync(ScreenshotSession session) =>
        StatsActions.OpenHousemateStatsAsync(session, Guid.Parse(HappieAppFixture.AliceId));

    // Bob last cooked more than 30 days before the fixed date, so the summary says there is no data while the timeline still shows his dishes.
    private static async Task ReachRangeEmptyAsync(ScreenshotSession session)
    {
        await StatsActions.OpenHousemateStatsAsync(session, Guid.Parse(HappieAppFixture.BobId));
        await session.Page.Locator(".housemate-stats-page__empty-state").WaitForAsync();
    }

    // A guest that never attended: no summary, no ring and an empty timeline.
    private static async Task ReachEmptyAsync(ScreenshotSession session)
    {
        var ids = await ScreenshotStatsSeed.EnsureAsync(session.Fixture);

        await StatsActions.OpenHousemateStatsAsync(session, ids.IdleGuest);
        await session.Page.Locator(".timeline-chart--empty").WaitForAsync();
        await session.Page.Locator(".housemate-stats-page__empty-state").WaitForAsync();
    }

    private static async Task ReachLoadingAsync(ScreenshotSession session)
    {
        await ScreenshotStatsSeed.EnsureAsync(session.Fixture);
        await StatsActions.HoldAsync(session, StatsActions.HousemateStatisticsPattern, StatsActions.HousemateTimelinePattern);

        await session.Page.GotoAsync($"/housemates/{HappieAppFixture.AliceId}/stats");
        await session.Page.Locator(".housemate-stats-page .loading-delayed").WaitForAsync();
    }

    // The statistics of a guest: the guest cooked on both days that the guest attended, so the cook ratio is 100%.
    private static async Task ReachGuestPersonAsync(ScreenshotSession session)
    {
        var ids = await ScreenshotStatsSeed.EnsureAsync(session.Fixture);

        await StatsActions.OpenHousemateStatsAsync(session, ids.StatsGuest);
        await session.Page.Locator(".cook-ratio-ring").WaitForAsync();
    }
}
