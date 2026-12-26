using Happie.E2ETests.Infrastructure;
using Microsoft.Playwright;

namespace Happie.E2ETests.Screenshots;

/// <summary>
/// The drivers of the chart and component states on the statistics pages: DonutChart, CookRatioRing, TimelineChart and TimeRangeSelector.
/// The populated, empty and loading looks of the charts are the HousemateStatsPage and DishStatsPage states, because the charts only render inside them.
/// </summary>
public static class StatsChartScreenshotStates
{
    private static readonly Guid AliceId = Guid.Parse(HappieAppFixture.AliceId);
    private static readonly Guid BobId = Guid.Parse(HappieAppFixture.BobId);

    public static IReadOnlyDictionary<string, Func<ScreenshotSession, Task>> Drivers { get; } = new Dictionary<string, Func<ScreenshotSession, Task>>
    {
        ["donut-chart-populated"] = ReachDonutPopulatedAsync,
        ["donut-chart-single-segment"] = ReachDonutSingleSegmentAsync,
        ["donut-chart-info-open"] = ReachDonutInfoOpenAsync,
        ["cook-ratio-ring-populated"] = ReachRingPopulatedAsync,
        ["cook-ratio-ring-zero"] = ReachRingZeroAsync,
        ["cook-ratio-ring-full"] = ReachRingFullAsync,
        ["cook-ratio-ring-info-open"] = ReachRingInfoOpenAsync,
        ["timeline-chart-expanded"] = ReachTimelineExpandedAsync,
        ["timeline-chart-long-label"] = ReachTimelineLongLabelAsync,
        ["time-range-selector-3-months"] = ReachRange3MonthsAsync,
        ["time-range-selector-1-year"] = ReachRange1YearAsync,
        ["time-range-selector-all-time"] = ReachRangeAllTimeAsync,
        ["time-range-selector-loading"] = ReachRangeLoadingAsync,
    };

    private static async Task ReachDonutPopulatedAsync(ScreenshotSession session)
    {
        await StatsActions.OpenHousemateStatsAsync(session, AliceId);
        await StatsActions.ScrollToAsync(session.Page.Locator(".donut-chart"));
    }

    // The roast was cooked once in the last 30 days, by one person, so the donut has one segment.
    private static async Task ReachDonutSingleSegmentAsync(ScreenshotSession session)
    {
        var ids = await ScreenshotStatsSeed.EnsureAsync(session.Fixture);

        await StatsActions.OpenDishStatsAsync(session, ids.Roast);
        await StatsActions.ScrollToAsync(session.Page.Locator(".donut-chart"));
    }

    private static async Task ReachDonutInfoOpenAsync(ScreenshotSession session)
    {
        await StatsActions.OpenHousemateStatsAsync(session, AliceId);
        await session.Page.Locator(".donut-chart__info-btn").ClickAsync();
        await session.Page.Locator(".donut-chart__info-wrapper--open").WaitForAsync();
        await StatsActions.ScrollToAsync(session.Page.Locator(".donut-chart"));
    }

    private static async Task ReachRingPopulatedAsync(ScreenshotSession session)
    {
        await StatsActions.OpenHousemateStatsAsync(session, AliceId);
        await StatsActions.ScrollToAsync(session.Page.Locator(".cook-ratio-ring"));
    }

    // Bob has eating-in days in the last 30 days and no chef day, so the ring shows 0%.
    private static async Task ReachRingZeroAsync(ScreenshotSession session)
    {
        await StatsActions.OpenHousemateStatsAsync(session, BobId);
        await StatsActions.ScrollToAsync(session.Page.Locator(".cook-ratio-ring"));
    }

    // The guest cooked on every day that the guest attended, so the ring is full.
    private static async Task ReachRingFullAsync(ScreenshotSession session)
    {
        var ids = await ScreenshotStatsSeed.EnsureAsync(session.Fixture);

        await StatsActions.OpenHousemateStatsAsync(session, ids.StatsGuest);
        await StatsActions.ScrollToAsync(session.Page.Locator(".cook-ratio-ring"));
    }

    private static async Task ReachRingInfoOpenAsync(ScreenshotSession session)
    {
        await StatsActions.OpenHousemateStatsAsync(session, AliceId);
        await session.Page.Locator(".cook-ratio-ring__info-btn").ClickAsync();
        await session.Page.Locator(".cook-ratio-ring__info-wrapper--open").WaitForAsync();
        await StatsActions.ScrollToAsync(session.Page.Locator(".cook-ratio-ring"));
    }

    private static async Task ReachTimelineExpandedAsync(ScreenshotSession session)
    {
        await StatsActions.OpenHousemateStatsAsync(session, AliceId);
        await session.Page.Locator(".timeline-chart__expand-btn").ClickAsync();
        await session.Page.Locator(".timeline-chart__scroll--expanded").WaitForAsync();
    }

    // A long press on a label that is cut off shows the full label. A touch event does the same on both devices.
    private static async Task ReachTimelineLongLabelAsync(ScreenshotSession session)
    {
        await StatsActions.OpenHousemateStatsAsync(session, AliceId);

        var labelCell = session.Page.Locator(".timeline-chart__label-cell").Filter(new LocatorFilterOptions { HasTextString = "Sunday roast" });
        await labelCell.EvaluateAsync(
            "x => { const touch = new Touch({ identifier: 1, target: x, clientX: 0, clientY: 0 }); x.dispatchEvent(new TouchEvent('touchstart', { bubbles: true, cancelable: true, touches: [touch], targetTouches: [touch], changedTouches: [touch] })); }");
        await session.Page.Locator(".timeline-chart__label-overlay").WaitForAsync();
    }

    private static async Task ReachRange3MonthsAsync(ScreenshotSession session)
    {
        await StatsActions.OpenHousemateStatsAsync(session, AliceId);
        await StatsActions.SelectRangeAsync(session, "3mo", "housemate-stats-page");
    }

    private static async Task ReachRange1YearAsync(ScreenshotSession session)
    {
        await StatsActions.OpenHousemateStatsAsync(session, AliceId);
        await StatsActions.SelectRangeAsync(session, "1yr", "housemate-stats-page");
    }

    private static async Task ReachRangeAllTimeAsync(ScreenshotSession session)
    {
        await StatsActions.OpenHousemateStatsAsync(session, AliceId);
        await StatsActions.SelectRangeAsync(session, "All", "housemate-stats-page");
    }

    // The statistics request of the new range is held, so the old numbers show dimmed with the loading indicator on top.
    private static async Task ReachRangeLoadingAsync(ScreenshotSession session)
    {
        await StatsActions.OpenHousemateStatsAsync(session, AliceId);
        await StatsActions.HoldAsync(session, StatsActions.HousemateStatisticsPattern);

        await session.Page.Locator(".time-range-selector__pill").Filter(new LocatorFilterOptions { HasTextString = "3mo" }).ClickAsync();
        await session.Page.Locator(".housemate-stats-page__stats-overlay").WaitForAsync();
    }
}
