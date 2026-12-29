using Happie.E2ETests.Infrastructure;
using Microsoft.Playwright;

namespace Happie.E2ETests;

public class TimelineScrollJumpTests : E2ETestBase
{
    private const string DishDescription = "Timeline scroll dish";
    private const string ScrollSelector = ".timeline-chart__scroll";
    private const string HeaderCellSelector = ".timeline-chart__day-row .timeline-chart__header-cell";

    // The allowed difference in pixels between the anchor position before and after the month is loaded.
    private const double PositionTolerance = 1;

    public TimelineScrollJumpTests(HappieAppFixture fixture) : base(fixture)
    {
    }

    public static TheoryData<DeviceType, bool> Cases => new()
    {
        { DeviceType.Phone, true },
        { DeviceType.Desktop, true },
        { DeviceType.Phone, false },
        { DeviceType.Desktop, false },
    };

    [Theory]
    [MemberData(nameof(Cases))]
    public async Task LoadEarlierMonth_ScrolledToLeftEdge_KeepsVisibleDateColumnInPlace(DeviceType device, bool loadedMonthHasCookingDays)
    {
        // Arrange.
        var guestId = await SeedGuestWithHistoryAsync(loadedMonthHasCookingDays);
        var page = await NewPageAsync(device);
        await OpenStatsAsync(page, guestId);
        var cellCountBefore = await page.Locator(HeaderCellSelector).CountAsync();

        // Act.
        var positionBeforeLoad = await ScrollToLeftEdgeAndMarkAnchorAsync(page);
        await page.WaitForFunctionAsync($"count => document.querySelectorAll('{HeaderCellSelector}').length > count", cellCountBefore);
        await WaitForStableCellCountAsync(page);
        var positionAfterLoad = await GetAnchorPositionAsync(page);

        // Assert.
        Assert.InRange(positionAfterLoad - positionBeforeLoad, -PositionTolerance, PositionTolerance);
    }

    // Creates a guest that cooked this month, last month and five months ago. The page first shows this month and the two before it,
    // so the first month that loads on scrolling is three months ago and the floor lies two months further back.
    private async Task<Guid> SeedGuestWithHistoryAsync(bool loadedMonthHasCookingDays)
    {
        var api = Fixture.Api;
        var name = $"Timeline {Guid.NewGuid().ToString("N")[..8]}";
        await api.CreateGuestAsync(name);
        var guestId = (await api.GetGuestsAsync()).First(x => x.Name == name).Id;
        var dish = await api.EnsureSavedDishAsync(DishDescription);
        int[] monthsAgo = loadedMonthHasCookingDays ? [0, 1, 3, 5] : [0, 1, 5];

        foreach (var months in monthsAgo)
        {
            var day = CreateFirstOfMonth(months);
            await api.AddGuestToDayAsync(day, guestId);
            await api.SetGuestChefAsync(day, guestId, true);
            await api.LinkDishesAsync(day, [dish.Id]);
        }

        return guestId;
    }

    private static async Task OpenStatsAsync(IPage page, Guid guestId)
    {
        await page.GotoAsync($"/housemates/{guestId}/stats");
        await page.Locator(".timeline-chart__dot").First.WaitForAsync();

        // The chart scrolls once to the right edge on init, so scrollLeft is above 0 when the chart is ready.
        await page.WaitForFunctionAsync($"() => {{ const element = document.querySelector('{ScrollSelector}'); return element.scrollWidth > element.clientWidth && element.scrollLeft > 0; }}");
        await WaitForStableCellCountAsync(page);
    }

    // Scrolls to the end of the placeholder, which triggers the load of the next earlier month, and, in the same task,
    // marks the first date column right of the sticky label column.
    // The anchor is counted from the end of the list, because the loaded month is prepended and the end stays the same.
    private static async Task<double> ScrollToLeftEdgeAndMarkAnchorAsync(IPage page)
    {
        return await page.EvaluateAsync<double>(
            @"([scrollSelector, cellSelector]) => {
                const scrollElement = document.querySelector(scrollSelector);
                const placeholder = scrollElement.querySelector('.timeline-chart__placeholder');
                scrollElement.scrollLeft = placeholder ? placeholder.offsetWidth : 0;
                const cells = Array.from(document.querySelectorAll(cellSelector));
                const dataLeft = document.querySelector('.timeline-chart__corner-cell').getBoundingClientRect().right;
                const anchorIndex = cells.findIndex(x => x.getBoundingClientRect().left >= dataLeft - 0.5);
                window.__timelineAnchorFromEnd = cells.length - 1 - anchorIndex;
                return cells[anchorIndex].getBoundingClientRect().left;
            }",
            new[] { ScrollSelector, HeaderCellSelector });
    }

    private static async Task<double> GetAnchorPositionAsync(IPage page)
    {
        return await page.EvaluateAsync<double>(
            @"(cellSelector) => {
                const cells = Array.from(document.querySelectorAll(cellSelector));
                return cells[cells.length - 1 - window.__timelineAnchorFromEnd].getBoundingClientRect().left;
            }",
            HeaderCellSelector);
    }

    // Waits until the number of loaded day columns has not changed for half a second, so every month that the chart loads in a row has been rendered.
    // The scroll width stays constant because of the placeholder, so it cannot show that a load has finished.
    private static async Task WaitForStableCellCountAsync(IPage page)
    {
        await page.WaitForFunctionAsync(
            @"(cellSelector) => {
                const count = document.querySelectorAll(cellSelector).length;
                const now = performance.now();
                if (window.__timelineStableCount !== count) {
                    window.__timelineStableCount = count;
                    window.__timelineStableSince = now;
                }
                return now - window.__timelineStableSince >= 500;
            }",
            HeaderCellSelector,
            new PageWaitForFunctionOptions { PollingInterval = 50 });
    }

    private static string CreateFirstOfMonth(int monthsAgo)
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        return new DateOnly(today.Year, today.Month, 1).AddMonths(-monthsAgo).ToString("yyyy-MM-dd");
    }
}
