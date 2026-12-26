namespace Happie.E2ETests.Screenshots;

/// <summary>
/// The drivers of the DishStatsPage states. The page redirects to the saved dishes page when a request fails, so it has no error state.
/// </summary>
public static class DishStatsScreenshotStates
{
    public static IReadOnlyDictionary<string, Func<ScreenshotSession, Task>> Drivers { get; } = new Dictionary<string, Func<ScreenshotSession, Task>>
    {
        ["dish-stats-populated"] = ReachPopulatedAsync,
        ["dish-stats-all-time"] = ReachAllTimeAsync,
        ["dish-stats-range-empty"] = ReachRangeEmptyAsync,
        ["dish-stats-range-loading"] = ReachRangeLoadingAsync,
        ["dish-stats-empty"] = ReachEmptyAsync,
        ["dish-stats-loading"] = ReachLoadingAsync,
    };

    private static async Task ReachPopulatedAsync(ScreenshotSession session)
    {
        var ids = await ScreenshotStatsSeed.EnsureAsync(session.Fixture);

        await StatsActions.OpenDishStatsAsync(session, ids.Spaghetti);
        await session.Page.Locator(".dish-stats-page__summary-grid").WaitForAsync();
        await session.Page.Locator(".donut-chart").WaitForAsync();
    }

    private static async Task ReachAllTimeAsync(ScreenshotSession session)
    {
        await ReachPopulatedAsync(session);
        await StatsActions.SelectRangeAsync(session, "All", "dish-stats-page");
        await session.Page.Locator(".dish-stats-page__summary-single").WaitForAsync();
    }

    // The pancakes were last served more than 30 days before the fixed date. The summary is empty and the timeline still shows the older days.
    private static async Task ReachRangeEmptyAsync(ScreenshotSession session)
    {
        var ids = await ScreenshotStatsSeed.EnsureAsync(session.Fixture);

        await StatsActions.OpenDishStatsAsync(session, ids.Pancakes);
        await session.Page.Locator(".dish-stats-page__empty-state").WaitForAsync();
        await session.Page.Locator(".timeline-chart__dot").First.WaitForAsync();
    }

    private static async Task ReachRangeLoadingAsync(ScreenshotSession session)
    {
        await ReachPopulatedAsync(session);
        await StatsActions.HoldAsync(session, StatsActions.DishStatisticsPattern);

        await session.Page.Locator(".time-range-selector__pill").Filter(new() { HasTextString = "3mo" }).ClickAsync();
        await session.Page.Locator(".dish-stats-page__stats-overlay").WaitForAsync();
    }

    // A dish that was never served: no timeline and only the empty message.
    private static async Task ReachEmptyAsync(ScreenshotSession session)
    {
        var ids = await ScreenshotStatsSeed.EnsureAsync(session.Fixture);

        await session.Page.GotoAsync($"/saved-dishes/{ids.Risotto}/stats");
        await session.Page.Locator(".dish-stats-page__title").WaitForAsync();
        await session.Page.Locator(".dish-stats-page__empty-state").WaitForAsync();
    }

    private static async Task ReachLoadingAsync(ScreenshotSession session)
    {
        var ids = await ScreenshotStatsSeed.EnsureAsync(session.Fixture);
        await StatsActions.HoldAsync(session, StatsActions.DishStatisticsPattern, StatsActions.DishTimelinePattern);

        await session.Page.GotoAsync($"/saved-dishes/{ids.Spaghetti}/stats");
        await session.Page.Locator(".dish-stats-page .loading-delayed").WaitForAsync();
    }
}
