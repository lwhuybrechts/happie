using Microsoft.Playwright;

namespace Happie.E2ETests.Screenshots;

/// <summary>The navigation and clicks on the statistics pages that the screenshot states share.</summary>
public static class StatsActions
{
    /// <summary>The pattern of the statistics request of a housemate or guest. The query string is part of the URL.</summary>
    public const string HousemateStatisticsPattern = @"housemates/[^/]+/statistics\?.*";

    /// <summary>The pattern of the timeline request of a housemate or guest.</summary>
    public const string HousemateTimelinePattern = @"housemates/[^/]+/timeline\?.*";

    /// <summary>The pattern of the statistics request of a saved dish.</summary>
    public const string DishStatisticsPattern = @"saved-dishes/[^/]+/statistics\?.*";

    /// <summary>The pattern of the timeline request of a saved dish.</summary>
    public const string DishTimelinePattern = @"saved-dishes/[^/]+/timeline\?.*";

    /// <summary>Seeds the statistics data and opens the statistics page of a housemate or guest when the title shows.</summary>
    public static async Task OpenHousemateStatsAsync(ScreenshotSession session, Guid personId)
    {
        await ScreenshotStatsSeed.EnsureAsync(session.Fixture);
        await session.Page.GotoAsync($"/housemates/{personId}/stats");
        await session.Page.Locator(".housemate-stats-page__title").WaitForAsync();
        await session.Page.Locator(".time-range-selector").WaitForAsync();
        await WaitForTimelineAsync(session);
        await WaitForSettledLayoutAsync(session);
    }

    /// <summary>Seeds the statistics data and opens the statistics page of a saved dish when the title shows.</summary>
    public static async Task OpenDishStatsAsync(ScreenshotSession session, Guid savedDishId)
    {
        await ScreenshotStatsSeed.EnsureAsync(session.Fixture);
        await session.Page.GotoAsync($"/saved-dishes/{savedDishId}/stats");
        await session.Page.Locator(".dish-stats-page__title").WaitForAsync();
        await session.Page.Locator(".time-range-selector").WaitForAsync();
        await WaitForTimelineAsync(session);
        await WaitForSettledLayoutAsync(session);
    }

    /// <summary>Holds the statistics and timeline requests of the page, so the page shows its loading state, and releases them after the capture.</summary>
    public static async Task HoldAsync(ScreenshotSession session, params string[] apiPathPatterns)
    {
        foreach (var pattern in apiPathPatterns)
        {
            var release = await ScreenshotRoutes.HoldAsync(session.Page, "GET", pattern);
            session.RunAfterCapture(() =>
            {
                release.TrySetResult();
                return Task.CompletedTask;
            });
        }
    }

    /// <summary>Clicks a pill of the time range selector and waits until the statistics of the new range have loaded.</summary>
    public static async Task SelectRangeAsync(ScreenshotSession session, string pillText, string pageClass)
    {
        var pill = session.Page.Locator(".time-range-selector__pill").Filter(new LocatorFilterOptions { HasTextString = pillText });

        await session.Page.RunAndWaitForResponseAsync(() => pill.ClickAsync(), x => x.Request.Method == "GET" && x.Url.Contains("/statistics"));
        await session.Page.Locator($".{pageClass}__stats-container--loading").WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Detached });
    }

    /// <summary>
    /// Scrolls an element to the middle of the screen, so a screenshot shows a chart that lies below the first screen.
    /// The scroll is instant, because Bootstrap sets smooth scrolling and a screenshot would catch the page halfway.
    /// </summary>
    public static async Task ScrollToAsync(ILocator element)
    {
        // An info text that just opened grows with a transition. Scrolling before it ends centers the chart on a height that still changes.
        await element.Page.EvaluateAsync("() => Promise.all(document.getAnimations().filter(x => x.effect?.getTiming().iterations !== Infinity).map(x => x.finished.catch(() => null)))");
        await element.EvaluateAsync("x => x.scrollIntoView({ block: 'center', behavior: 'instant' })");
    }

    // The push banner and the remaining requests change the height above the charts. A scroll before they finish lands on a different spot.
    private static async Task WaitForSettledLayoutAsync(ScreenshotSession session)
    {
        await session.WaitForPushBannerAsync();
        await session.WaitForQuietApiAsync();
    }

    /// <summary>Waits until the timeline has drawn its dots and can scroll (it starts at the newest day, so scrollLeft is above 0), or shows its empty message.</summary>
    private static async Task WaitForTimelineAsync(ScreenshotSession session)
    {
        await session.Page.Locator(".timeline-chart").First.WaitForAsync();

        if (await session.Page.Locator(".timeline-chart__dot").CountAsync() == 0)
            return;

        try
        {
            await session.Page.WaitForFunctionAsync(
                "() => { const element = document.querySelector('.timeline-chart__scroll'); return element !== null && element.scrollLeft > 0; }",
                null,
                new PageWaitForFunctionOptions { Timeout = 5_000 });
        }
        catch (TimeoutException)
        {
            // A timeline that fits the screen does not scroll, so there is nothing to wait for.
        }
    }
}
