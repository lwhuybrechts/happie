using Happie.E2ETests.Infrastructure;
using Microsoft.Playwright;

namespace Happie.E2ETests.Screenshots;

/// <summary>The drivers of the open dialog states.</summary>
public static class ModalScreenshotStates
{
    public static IReadOnlyDictionary<string, Func<ScreenshotSession, Task>> Drivers { get; } = new Dictionary<string, Func<ScreenshotSession, Task>>
    {
        ["nudge-modal-default"] = ReachNudgeDefaultAsync,
        ["nudge-modal-custom-message"] = ReachNudgeCustomMessageAsync,
        ["nudge-modal-recipient-toggled"] = ReachNudgeRecipientToggledAsync,
        ["nudge-modal-send-error"] = ReachNudgeSendErrorAsync,
        ["saved-dish-modal-default"] = ReachSavedDishDefaultAsync,
        ["saved-dish-modal-selected"] = ReachSavedDishSelectedAsync,
        ["saved-dish-modal-empty"] = ReachSavedDishEmptyAsync,
        ["color-picker-modal-default"] = ReachColorPickerDefaultAsync,
        ["confirm-modal-saved-dish"] = ReachConfirmSavedDishAsync,
        ["confirm-modal-housemate"] = ReachConfirmHousemateAsync,
        ["confirm-modal-guest"] = ReachConfirmGuestAsync,
        ["guest-selection-modal-list"] = ReachGuestSelectionListAsync,
        ["guest-selection-modal-new-guest-form"] = ReachGuestSelectionNewGuestFormAsync,
        ["guest-selection-modal-empty"] = ReachGuestSelectionEmptyAsync,
        ["guest-selection-modal-create-error"] = ReachGuestSelectionCreateErrorAsync,
        ["guest-password-modal-default"] = ReachGuestPasswordDefaultAsync,
        ["settings-modal-default"] = ReachSettingsDefaultAsync,
        ["settings-modal-theme-system"] = ReachSettingsThemeSystemAsync,
        ["settings-modal-theme-light"] = ReachSettingsThemeLightAsync,
        ["settings-modal-theme-dark"] = ReachSettingsThemeDarkAsync,
        ["settings-modal-locale-nl"] = ReachSettingsLocaleNlAsync,
    };

    private static async Task ReachNudgeDefaultAsync(ScreenshotSession session)
    {
        await session.GotoDayPlanAsync();
        await DayPlanActions.OpenNudgeDialogAsync(session);
        await session.Page.Locator(".nudge-modal__recipient-chip").First.WaitForAsync();
    }

    private static async Task ReachNudgeCustomMessageAsync(ScreenshotSession session)
    {
        await ReachNudgeDefaultAsync(session);
        await session.Page.Locator(".nudge-modal__tab", new PageLocatorOptions { HasTextString = "Custom" }).ClickAsync();
        await session.Page.Locator(".nudge-modal__custom-input").FillAsync("Dinner in 10 min");
    }

    private static async Task ReachNudgeRecipientToggledAsync(ScreenshotSession session)
    {
        await ReachNudgeDefaultAsync(session);
        await session.Page.Locator(".nudge-modal__recipient-chip").First.ClickAsync();
    }

    private static async Task ReachNudgeSendErrorAsync(ScreenshotSession session)
    {
        await ScreenshotRoutes.RespondAsync(session.Page, "POST", "days/[^/]+/nudge", 500);
        await ReachNudgeDefaultAsync(session);

        // The send button needs at least one recipient.
        if (await session.Page.Locator(".nudge-modal__recipient-chip--selected").CountAsync() == 0)
            await session.Page.Locator(".nudge-modal__recipient-chip").First.ClickAsync();

        await session.Page.Locator(".nudge-modal__send-btn").ClickAsync();
        await session.Page.Locator(".modal-shell__error").WaitForAsync();
    }

    private static async Task ReachSavedDishDefaultAsync(ScreenshotSession session)
    {
        await session.GotoDayPlanAsync();
        await DayPlanActions.OpenSavedDishDialogAsync(session);
        await session.Page.Locator(".saved-dish-modal__dish-btn").First.WaitForAsync();
    }

    private static async Task ReachSavedDishSelectedAsync(ScreenshotSession session)
    {
        await ReachSavedDishDefaultAsync(session);
        await session.Page.Locator(".saved-dish-modal__dish-btn").Nth(0).ClickAsync();
        await session.Page.Locator(".saved-dish-modal__dish-btn").Nth(1).ClickAsync();
        await session.Page.Locator(".saved-dish-modal__dish-btn--selected").First.WaitForAsync();
    }

    private static async Task ReachSavedDishEmptyAsync(ScreenshotSession session)
    {
        await ScreenshotRoutes.RespondAsync(session.Page, "GET", "saved-dishes", 200, "[]");
        await session.GotoDayPlanAsync();
        await DayPlanActions.OpenSavedDishDialogAsync(session);
        await session.Page.Locator(".saved-dish-modal__empty").WaitForAsync();
    }

    private static async Task ReachColorPickerDefaultAsync(ScreenshotSession session)
    {
        await HousematesActions.OpenAsync(session, waitForGuests: false);
        await session.Page.Locator("button[aria-label='Change color for Alice']").First.ClickAsync();
        await session.WaitForDialogAsync();
    }

    private static async Task ReachConfirmSavedDishAsync(ScreenshotSession session)
    {
        await session.Page.GotoAsync("/saved-dishes");
        await session.Page.Locator($"button[aria-label='Delete {HappieAppFixture.SavedDishPrefix} 01']").ClickAsync();
        await session.WaitForDialogAsync();
    }

    private static async Task ReachConfirmHousemateAsync(ScreenshotSession session)
    {
        // The guest list loads after the housemates. Waiting for it keeps the page layout and the scroll position the same in every run.
        await HousematesActions.OpenAsync(session);
        await HousematesActions.ClickDeleteAsync(session, "Bob");
    }

    private static async Task ReachConfirmGuestAsync(ScreenshotSession session)
    {
        await HousematesActions.OpenAsync(session);
        await HousematesActions.ClickDeleteAsync(session, HousematesActions.GuestName);
    }

    private static async Task ReachGuestSelectionListAsync(ScreenshotSession session)
    {
        await session.GotoDayPlanAsync();
        await DayPlanActions.OpenGuestDialogAsync(session);
        await session.Page.Locator(".guest-modal__guest-btn").First.WaitForAsync();
    }

    private static async Task ReachGuestSelectionNewGuestFormAsync(ScreenshotSession session)
    {
        await ReachGuestSelectionListAsync(session);
        await OpenNewGuestFormAsync(session);
        await session.Page.Locator("input[aria-label='Password (optional)']").FillAsync("too-short");
        await session.Page.Locator(".guest-modal__hint--invalid").WaitForAsync();
    }

    private static async Task ReachGuestSelectionEmptyAsync(ScreenshotSession session)
    {
        await ScreenshotRoutes.RespondAsync(session.Page, "GET", "guests", 200, "[]");
        await session.GotoDayPlanAsync();
        await DayPlanActions.OpenGuestDialogAsync(session);
        await session.Page.Locator(".guest-modal__message").WaitForAsync();
    }

    private static async Task ReachGuestSelectionCreateErrorAsync(ScreenshotSession session)
    {
        await ScreenshotRoutes.RespondAsync(session.Page, "POST", "guests", 500);
        await ReachGuestSelectionListAsync(session);
        await OpenNewGuestFormAsync(session);
        await session.Page.Locator(".guest-modal__create-btn").ClickAsync();
        await session.Page.Locator(".modal-shell__error").WaitForAsync();
    }

    private static async Task ReachGuestPasswordDefaultAsync(ScreenshotSession session)
    {
        await HousematesActions.OpenAsync(session);
        await HousematesActions.OpenMenuAsync(session, HousematesActions.GuestName);
        await session.Page.Locator(".overflow-menu__item", new PageLocatorOptions { HasTextString = "Change password" }).ClickAsync();
        await session.WaitForDialogAsync();
        await session.Page.Locator("input[aria-label='New password']").FillAsync("too-short");
    }

    private static async Task ReachSettingsDefaultAsync(ScreenshotSession session)
    {
        await session.GotoDayPlanAsync();
        await OpenSettingsDialogAsync(session);
    }

    // The theme pill that is active shows the choice, so every pill gets a picture.
    private static async Task ReachSettingsThemeAsync(ScreenshotSession session, string pillLabel)
    {
        await ReachSettingsDefaultAsync(session);
        await session.Page.Locator($"button[aria-label='{pillLabel}']").ClickAsync();
        await session.Page.Locator($"button[aria-label='{pillLabel}'][aria-pressed='true']").WaitForAsync();
    }

    private static Task ReachSettingsThemeSystemAsync(ScreenshotSession session) =>
        ReachSettingsThemeAsync(session, "Use the device appearance");

    private static Task ReachSettingsThemeLightAsync(ScreenshotSession session) =>
        ReachSettingsThemeAsync(session, "Use the light appearance");

    private static Task ReachSettingsThemeDarkAsync(ScreenshotSession session) =>
        ReachSettingsThemeAsync(session, "Use the dark appearance");

    // Switching the language reloads the app, so the dialog is opened again in Dutch.
    private static async Task ReachSettingsLocaleNlAsync(ScreenshotSession session)
    {
        await ReachSettingsDefaultAsync(session);
        await session.Page.EvaluateAsync("sessionStorage.setItem('keepLocale', '1')");
        await session.Page.Locator(".settings-modal__body .locale-btn", new PageLocatorOptions { HasTextString = "NL" }).ClickAsync();
        await session.Page.Locator(ModalScenarios.DialogSelector).WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Detached });
        await session.Page.WaitForLoadStateAsync(LoadState.Load);
        await session.Page.Locator("button[aria-haspopup='dialog']").First.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Attached });
        await OpenSettingsDialogAsync(session);
        await session.Page.Locator(".settings-modal__body .locale-btn--active", new PageLocatorOptions { HasTextString = "NL" }).WaitForAsync();
    }

    private static async Task OpenSettingsDialogAsync(ScreenshotSession session)
    {
        var settingsButton = session.Page.Locator("button[aria-haspopup='dialog']");
        if (await settingsButton.CountAsync() == 0)
            throw new ScreenshotStateUnavailableException("The app has no Settings button yet.");

        // The header and the sidebar each render a button and only one is visible per viewport.
        await settingsButton.Filter(new LocatorFilterOptions { Visible = true }).First.ClickAsync();
        await session.WaitForDialogAsync();
    }

    // Opens the new guest form and fills a name, so the create button is enabled.
    private static async Task OpenNewGuestFormAsync(ScreenshotSession session)
    {
        await session.Page.Locator(".guest-modal__new-btn").ClickAsync();
        await session.Page.Locator("input[aria-label='Guest name']").FillAsync("Charlie");
    }
}
