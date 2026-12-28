using Happie.E2ETests.Infrastructure;
using Microsoft.Playwright;

namespace Happie.E2ETests;

// Preservation checks for the timeline chart on DishStatsPage. They describe behavior that must stay the same
// when the scroll jump on loading an earlier month is fixed (see .kiro/specs/timeline-scroll-jump).
public class DishStatsTimelinePreservationTests : E2ETestBase
{
    private const string ScrollSelector = ".timeline-chart__scroll";
    private const string HeaderCellSelector = ".timeline-chart__day-row .timeline-chart__header-cell";

    // The allowed difference in pixels between the scroll position and the right edge.
    private const double EdgeTolerance = 2;

    public DishStatsTimelinePreservationTests(HappieAppFixture fixture) : base(fixture)
    {
    }

    [Theory]
    [InlineData(DeviceType.Phone)]
    [InlineData(DeviceType.Desktop)]
    public async Task OpenStats_DishWithHistory_ScrollsTimelineToRightEdge(DeviceType device)
    {
        // Arrange.
        var dishId = await SeedDishWithHistoryAsync(CreateDayOfMonth(0, device));
        var page = await NewPageAsync(device);

        // Act.
        await page.GotoAsync($"/saved-dishes/{dishId}/stats");
        await page.Locator(".timeline-chart__dot").First.WaitForAsync();
        await WaitForInitialScrollAsync(page);
        var distanceToRightEdge = await GetDistanceToRightEdgeAsync(page);

        // Assert.
        Assert.InRange(distanceToRightEdge, -EdgeTolerance, EdgeTolerance);
    }

    [Theory]
    [InlineData(DeviceType.Phone)]
    [InlineData(DeviceType.Desktop)]
    public async Task ScrollToLeftEdge_DishWithEarlierHistory_LoadsEarlierMonth(DeviceType device)
    {
        // Arrange.
        var dishId = await SeedDishWithHistoryAsync(CreateDayOfMonth(1, device));
        var page = await NewPageAsync(device);
        await page.GotoAsync($"/saved-dishes/{dishId}/stats");
        await page.Locator(".timeline-chart__dot").First.WaitForAsync();
        await WaitForInitialScrollAsync(page);
        var cellCountBefore = await page.Locator(HeaderCellSelector).CountAsync();

        // Act.
        await page.EvaluateAsync($"() => {{ document.querySelector('{ScrollSelector}').scrollLeft = 0; }}");
        await page.WaitForFunctionAsync($"count => document.querySelectorAll('{HeaderCellSelector}').length > count", cellCountBefore);
        var cellCountAfter = await page.Locator(HeaderCellSelector).CountAsync();

        // Assert.
        Assert.True(cellCountAfter > cellCountBefore);
    }

    // Creates a dish that a guest cooked last month and five months ago. The page first shows this month and the two before it,
    // so the five months old day lies before the first window and earlier months can be loaded.
    // Linking a dish replaces the dishes of the day, so every test case seeds its own day of the month and parallel tests do not overwrite each other.
    private async Task<Guid> SeedDishWithHistoryAsync(int dayOfMonth)
    {
        var api = Fixture.Api;
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var guestName = $"Dish timeline {suffix}";
        await api.CreateGuestAsync(guestName);
        var guestId = (await api.GetGuestsAsync()).First(x => x.Name == guestName).Id;
        var dish = await api.EnsureSavedDishAsync($"Dish timeline {suffix}");

        foreach (var monthsAgo in new[] { 1, 5 })
        {
            var day = CreateDay(monthsAgo, dayOfMonth);
            await api.AddGuestToDayAsync(day, guestId);
            await api.SetGuestChefAsync(day, guestId, true);
            await api.LinkDishesAsync(day, [dish.Id]);
        }

        return dish.Id;
    }

    // Waits until the chart has made its first scroll after rendering.
    private static async Task WaitForInitialScrollAsync(IPage page)
    {
        await page.WaitForFunctionAsync($"() => document.querySelector('{ScrollSelector}').scrollLeft > 0");
    }

    private static async Task<double> GetDistanceToRightEdgeAsync(IPage page)
    {
        return await page.EvaluateAsync<double>(
            @"(scrollSelector) => {
                const element = document.querySelector(scrollSelector);
                return element.scrollWidth - element.clientWidth - element.scrollLeft;
            }",
            ScrollSelector);
    }

    private static string CreateDay(int monthsAgo, int dayOfMonth)
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        return new DateOnly(today.Year, today.Month, dayOfMonth).AddMonths(-monthsAgo).ToString("yyyy-MM-dd");
    }

    // Gives every test case its own day of the month. Day 1 is left to TimelineScrollJumpTests.
    private static int CreateDayOfMonth(int testNumber, DeviceType device) =>
        10 + (testNumber * 2) + (device == DeviceType.Phone ? 0 : 1);
}
