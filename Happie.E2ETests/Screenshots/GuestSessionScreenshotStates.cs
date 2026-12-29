namespace Happie.E2ETests.Screenshots;

/// <summary>
/// The drivers of the states that a guest session shows. The states log in as the guest with a password through the login page.
/// The API lets a guest see today, later days and past days the guest attended (real clock), while the browser clock is fixed in March 2026. So the guest day plan states
/// use a day far in the future, and the past day states use days that the statistics seed lets the guest attend (see AUDIT.md).
/// </summary>
public static class GuestSessionScreenshotStates
{
    private const string GuestDay = "2027-06-01";
    private const string PasswordSelector = "input[type='password']";

    public static IReadOnlyDictionary<string, Func<ScreenshotSession, Task>> Drivers { get; } = new Dictionary<string, Func<ScreenshotSession, Task>>
    {
        ["guest-day-plan-not-attending"] = ReachDayPlanNotAttendingAsync,
        ["guest-day-plan-attending"] = ReachDayPlanAttendingAsync,
        ["guest-housemates-view"] = ReachHousematesViewAsync,
        ["guest-color-picker-modal"] = ReachColorPickerAsync,
        ["guest-settings-modal"] = ReachSettingsAsync,
        ["guest-push-help"] = ReachPushHelpAsync,
        ["guest-day-plan-past-attended"] = ReachDayPlanPastAttendedAsync,
        ["guest-calendar-past-attended"] = ReachCalendarPastAttendedAsync,
    };

    // The statistics seed adds the guest to this day, which lies before the fixed browser date and before the real date of any run.
    private const string PastAttendedDay = "2026-03-01";

    private static async Task ReachDayPlanPastAttendedAsync(ScreenshotSession session)
    {
        await LoginAsGuestAsync(session);
        await ScreenshotStatsSeed.EnsureAsync(session.Fixture);
        await session.Page.GotoAsync($"/day/{PastAttendedDay}");
        await session.InActivePanel(".attendance-section__row--guest").First.WaitForAsync();
    }

    private static async Task ReachCalendarPastAttendedAsync(ScreenshotSession session)
    {
        await LoginAsGuestAsync(session);
        await ScreenshotStatsSeed.EnsureAsync(session.Fixture);
        await session.Page.GotoAsync("/calendar");
        await session.Page.Locator(".calendar-grid").First.WaitForAsync();
    }

    private static async Task ReachDayPlanNotAttendingAsync(ScreenshotSession session)
    {
        await LoginAsGuestAsync(session);
        await session.Page.GotoAsync($"/day/{GuestDay}");
        await session.InActivePanel(".attendance-section__join-btn").WaitForAsync();
    }

    private static async Task ReachDayPlanAttendingAsync(ScreenshotSession session)
    {
        await ReachDayPlanNotAttendingAsync(session);
        await session.InActivePanel(".attendance-section__join-btn").ClickAsync();
        await session.InActivePanel(".attendance-section__row--guest").First.WaitForAsync();
    }

    private static async Task ReachHousematesViewAsync(ScreenshotSession session)
    {
        await LoginAsGuestAsync(session);
        await OpenHousematesAsync(session);
    }

    private static async Task ReachColorPickerAsync(ScreenshotSession session)
    {
        await LoginAsGuestAsync(session);
        await OpenHousematesAsync(session);
        await session.Page.Locator($"button[aria-label='Change color for {ScreenshotStatsSeed.StatsGuestName}']").First.ClickAsync();
        await session.WaitForDialogAsync();
    }

    private static async Task ReachSettingsAsync(ScreenshotSession session)
    {
        await LoginAsGuestAsync(session);
        await OpenHousematesAsync(session);
        await session.Page.Locator("button[aria-haspopup='dialog'] >> visible=true").First.ClickAsync();
        await session.WaitForDialogAsync();
    }

    private static async Task ReachPushHelpAsync(ScreenshotSession session)
    {
        await LoginAsGuestAsync(session);
        await session.Page.GotoAsync("/push-help");
        await session.Page.Locator(".push-help__title").WaitForAsync();
    }

    // Logs in with the password of the guest. The login page sends a guest straight to the day plan of today.
    private static async Task LoginAsGuestAsync(ScreenshotSession session)
    {
        await ScreenshotStatsSeed.EnsurePersistentAsync(session.Fixture);

        await session.Page.GotoAsync("/");

        var field = session.Page.Locator(PasswordSelector);
        await field.FillAsync(ScreenshotStatsSeed.StatsGuestPassword);
        await field.PressAsync("Tab");
        await session.Page.Locator(".login-btn").ClickAsync();
        await session.Page.WaitForURLAsync("**/day/**");
    }

    private static async Task OpenHousematesAsync(ScreenshotSession session)
    {
        await session.Page.GotoAsync("/housemates");
        await session.Page.Locator(".housemates-page__item").First.WaitForAsync();
    }
}
