using Happie.E2ETests.Infrastructure;
using Happie.Shared.Domain;
using Microsoft.Playwright;

namespace Happie.E2ETests.Screenshots;

/// <summary>The clicks and typing on the day plan page that the screenshot states share.</summary>
public static class DayPlanActions
{
    /// <summary>The name of the logged-in housemate.</summary>
    public const string ActiveHousemateName = "Alice";

    /// <summary>Sets the attendance of Alice and Bob by clicking their buttons.</summary>
    public static async Task SetAttendanceAsync(ScreenshotSession session, AttendanceStatus alice, AttendanceStatus bob)
    {
        await SetAttendanceAsync(session, "Alice", alice);
        await SetAttendanceAsync(session, "Bob", bob);
    }

    /// <summary>Clicks the status button of a housemate. On the phone, a collapsed row is expanded first, like a user does.</summary>
    public static async Task SetAttendanceAsync(ScreenshotSession session, string name, AttendanceStatus status)
    {
        var row = GetAttendanceRow(session, name);
        var target = row.Locator($"button[aria-label='{GetStatusLabel(status)}']");

        if (await target.GetAttributeAsync("aria-pressed") == "true")
            return;

        await ExpandRowAsync(row);
        await session.Page.RunAndWaitForResponseAsync(() => target.ClickAsync(), x => IsWrite(x, "/attendance/"));
        await row.Locator($"button[aria-label='{GetStatusLabel(status)}'][aria-pressed='true']").WaitForAsync();
    }

    /// <summary>Expands the attendance row of a housemate on the phone. Nothing happens on the desktop, where every button shows.</summary>
    public static async Task ExpandRowAsync(ILocator row)
    {
        var group = row.Locator(".attendance-section__btn-group");
        var classes = await group.GetAttributeAsync("class") ?? string.Empty;

        if (!classes.Contains("--collapsed"))
            return;

        await row.Locator(".attendance-section__btn--active").ClickAsync();
        await row.Locator(".attendance-section__btn-group--expanded").WaitForAsync();

        // The row ignores clicks while it animates, and the animation has no state that a test can wait for.
        await row.Page.WaitForTimeoutAsync(600);
    }

    /// <summary>Returns the attendance row of a housemate or guest in the visible day.</summary>
    public static ILocator GetAttendanceRow(ScreenshotSession session, string name) =>
        session.InActivePanel(".attendance-section__row").Filter(new LocatorFilterOptions { HasText = name });

    /// <summary>Makes a housemate the chef of the day.</summary>
    public static async Task SetChefAsync(ScreenshotSession session, string name)
    {
        var row = GetAttendanceRow(session, name);

        await ExpandRowAsync(row);
        await session.Page.RunAndWaitForResponseAsync(() => row.Locator($"button[aria-label='Chef status for {name}']").ClickAsync(), x => IsWrite(x, "/chef/"));
        await row.Locator(".attendance-section__chef-btn--active").WaitForAsync();
    }

    /// <summary>Opens the dish editor and types the description and the optional dinner time.</summary>
    public static async Task StartDishEditAsync(ScreenshotSession session, string description, string? dinnerTime = null)
    {
        await session.InActivePanel(".dish-panel__edit-btn").ClickAsync();
        await session.InActivePanel("input[aria-label='Dish description']").FillAsync(description);

        if (dinnerTime is not null)
            await session.InActivePanel("#dinner-time-input").FillAsync(dinnerTime);
    }

    /// <summary>Clicks the save button of the dish editor.</summary>
    public static Task ClickSaveDishAsync(ScreenshotSession session) =>
        session.InActivePanel(".dish-panel__action-btn--accept").ClickAsync();

    /// <summary>Plans a dish with a dinner time and waits until the saved dish shows.</summary>
    public static async Task SaveDishAsync(ScreenshotSession session, string description, string? dinnerTime = null)
    {
        await StartDishEditAsync(session, description, dinnerTime);
        await session.Page.RunAndWaitForResponseAsync(() => ClickSaveDishAsync(session), x => IsWrite(x, "/dish"));
        await session.InActivePanel(".dish-panel__dish-text").WaitForAsync();

        // The editor name and time show only after the day plan refreshes in the background. Waiting for them gives the same picture in every run.
        await session.InActivePanel(".dish-panel__meta").WaitForAsync();
    }

    /// <summary>Opens the comment field of the logged-in housemate and types the text.</summary>
    public static async Task StartCommentAsync(ScreenshotSession session, string text)
    {
        await session.InActivePanel($"[role='button'][aria-label='Edit comment for {ActiveHousemateName}']").ClickAsync();
        await session.InActivePanel(".comments-section__input").FillAsync(text);
    }

    /// <summary>Clicks the save button of the comment field.</summary>
    public static Task ClickSaveCommentAsync(ScreenshotSession session) =>
        session.InActivePanel("button[aria-label='Save comment']").ClickAsync();

    /// <summary>Adds the numbered seeded guests to the day through the guest dialog.</summary>
    public static async Task AddGuestsAsync(ScreenshotSession session, params int[] guestNumbers)
    {
        foreach (var number in guestNumbers)
        {
            await OpenGuestDialogAsync(session);

            var addButton = session.Page.Locator($"button[aria-label='Add {HappieAppFixture.GuestPrefix} {number:00} to this day']");
            await session.Page.RunAndWaitForResponseAsync(() => addButton.ClickAsync(), x => x.Request.Method == "POST" && x.Url.Contains("/guests"));
            await session.Page.Locator(ModalScenarios.DialogSelector).WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Detached });
        }
    }

    /// <summary>Clicks the add guest button and waits until the dialog shows its guests.</summary>
    public static async Task OpenGuestDialogAsync(ScreenshotSession session)
    {
        await session.InActivePanel("button[aria-label='Add guest']").ClickAsync();
        await session.WaitForDialogAsync();
        await session.Page.Locator(".guest-modal__loading").WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Detached });
    }

    /// <summary>Clicks the nudge button and waits until the dialog shows.</summary>
    public static async Task OpenNudgeDialogAsync(ScreenshotSession session)
    {
        await session.InActivePanel("button[aria-label='Send a reminder']").ClickAsync();
        await session.WaitForDialogAsync();
    }

    /// <summary>Opens the dish editor and switches to the saved dish picker.</summary>
    public static async Task OpenSavedDishDialogAsync(ScreenshotSession session)
    {
        await session.InActivePanel(".dish-panel__edit-btn").ClickAsync();
        await session.InActivePanel(".dish-panel__mode-toggle").ClickAsync();
        await session.WaitForDialogAsync();
    }

    private static bool IsWrite(IResponse response, string pathPart) =>
        response.Request.Method is "PUT" or "POST" or "DELETE" && response.Url.Contains(pathPart);

    private static string GetStatusLabel(AttendanceStatus status) => status switch
    {
        AttendanceStatus.EatingIn => "Eating in",
        AttendanceStatus.NotEatingIn => "Not eating in",
        AttendanceStatus.Unknown => "Unknown",
        _ => throw new InvalidOperationException($"Unhandled attendance status '{status}'."),
    };
}
