using Happie.E2ETests.Infrastructure;
using Happie.Shared.Domain;

namespace Happie.E2ETests.Screenshots;

/// <summary>The drivers of the CalendarPage states.</summary>
public static class CalendarScreenshotStates
{
    private static readonly DateOnly SelectedDate = new(2026, 3, 17);

    public static IReadOnlyDictionary<string, Func<ScreenshotSession, Task>> Drivers { get; } = new Dictionary<string, Func<ScreenshotSession, Task>>
    {
        ["calendar-today"] = ReachTodayAsync,
        ["calendar-selected-day"] = ReachSelectedDayAsync,
        ["calendar-other-month"] = ReachOtherMonthAsync,
        ["calendar-load-error"] = ReachLoadErrorAsync,
        ["calendar-loading"] = ReachLoadingAsync,
    };

    // The calendar request is held, so the page shows the loading indicator.
    private static async Task ReachLoadingAsync(ScreenshotSession session)
    {
        var release = await ScreenshotRoutes.HoldAsync(session.Page, "GET", @"days\?.*");
        session.RunAfterCapture(() =>
        {
            release.TrySetResult();
            return Task.CompletedTask;
        });

        await session.Page.GotoAsync("/calendar");

        // The sidebar and the mobile header both render an indicator, and only one of them is visible.
        await session.Page.Locator(".loading-indicator >> visible=true").First.WaitForAsync();
    }

    private static async Task ReachTodayAsync(ScreenshotSession session)
    {
        await SeedDotsAsync(session);
        await session.Page.GotoAsync("/calendar");
        await session.Page.Locator(".calendar-grid__cell--today").WaitForAsync();
        await session.Page.Locator(".calendar-grid__dot").First.WaitForAsync();
    }

    private static async Task ReachSelectedDayAsync(ScreenshotSession session)
    {
        await SeedDotsAsync(session);
        await session.Page.GotoAsync($"/calendar/{SelectedDate:yyyy-MM-dd}");
        await session.Page.Locator(".calendar-grid__cell--selected").WaitForAsync();
        await session.Page.Locator(".calendar-grid__dot").First.WaitForAsync();
    }

    private static async Task ReachOtherMonthAsync(ScreenshotSession session)
    {
        await SeedDotsAsync(session);
        await session.Page.GotoAsync("/calendar");
        await session.Page.Locator(".calendar-grid__cell--today").WaitForAsync();
        await session.Page.Locator(".date-nav__arrow--right").ClickAsync();
        await session.Page.Locator(".calendar-page__today-btn").WaitForAsync();
    }

    private static async Task ReachLoadErrorAsync(ScreenshotSession session)
    {
        await ScreenshotRoutes.RespondAsync(session.Page, "GET", @"days\?.*", 500);
        await session.Page.GotoAsync("/calendar");
        await session.Page.Locator("p[role='alert']").WaitForAsync();
    }

    /// <summary>Puts Alice, and every other day also Bob, on the calendar, so the days show dots.</summary>
    public static async Task SeedDotsAsync(HappieAppFixture fixture)
    {
        for (var index = 0; index < ScreenshotDates.CalendarDotDates.Count; index++)
        {
            var date = ScreenshotDates.CalendarDotDates[index].ToString("yyyy-MM-dd");
            await fixture.Api.SetAttendanceAsync(date, HappieAppFixture.AliceId, AttendanceStatus.EatingIn);

            if (index % 2 == 0)
                await fixture.Api.SetAttendanceAsync(date, HappieAppFixture.BobId, AttendanceStatus.EatingIn);
        }
    }

    private static Task SeedDotsAsync(ScreenshotSession session) =>
        SeedDotsAsync(session.Fixture);
}
