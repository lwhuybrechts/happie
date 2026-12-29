using System.Text.Json;
using Happie.E2ETests.Infrastructure;
using Microsoft.Playwright;

namespace Happie.E2ETests.Screenshots;

/// <summary>The drivers of the open dialog states.</summary>
public static class ModalScreenshotStates
{
    // The release notes that the release notes state shows, with two versions so the order and the date line are visible.
    private const string FixedReleaseNotes = """
        {
          "unreleased": [],
          "releases": [
            {
              "version": "1.0.10",
              "date": "2026-03-02",
              "notes": [
                { "nl": "Openbare gerechten toegevoegd", "en": "Public dishes added" },
                { "nl": "Diverse bugs opgelost", "en": "Various bugs fixed" }
              ]
            },
            {
              "version": "1.0.9",
              "date": "2026-02-14",
              "notes": [
                { "nl": "Donkere modus toegevoegd", "en": "Dark mode added" }
              ]
            }
          ]
        }
        """;

    public static IReadOnlyDictionary<string, Func<ScreenshotSession, Task>> Drivers { get; } = new Dictionary<string, Func<ScreenshotSession, Task>>
    {
        ["nudge-modal-default"] = ReachNudgeDefaultAsync,
        ["nudge-modal-custom-message"] = ReachNudgeCustomMessageAsync,
        ["nudge-modal-recipient-toggled"] = ReachNudgeRecipientToggledAsync,
        ["nudge-modal-send-error"] = ReachNudgeSendErrorAsync,
        ["nudge-modal-result-partial"] = ReachNudgeResultPartialAsync,
        ["nudge-modal-result-none-sent"] = ReachNudgeResultNoneSentAsync,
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
        ["settings-modal-version-link"] = ReachSettingsVersionLinkAsync,
        ["sidebar-version-link"] = ReachSidebarVersionLinkAsync,
        ["release-notes-view"] = ReachReleaseNotesViewAsync,
        ["release-notes-view-details"] = ReachReleaseNotesViewDetailsAsync,
        ["whats-new-modal-default"] = ReachWhatsNewDefaultAsync,
        ["whats-new-modal-previous-shown"] = ReachWhatsNewPreviousShownAsync,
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

    // The backend answer is replaced, so the result view shows without recipients that really lack a subscription.
    // The first selected recipient is skipped and the others count as received.
    private static async Task ReachNudgeResultPartialAsync(ScreenshotSession session)
    {
        // The baseline day has Bob as the only recipient. An attending guest on this state's own day (the day data is cleared before every device run)
        // gives the second recipient, so the baseline data of every other state stays the same.
        var guests = await session.Fixture.Api.GetGuestsAsync();
        var guest = guests.First(x => x.Name == HousematesActions.GuestName);
        await session.Fixture.Api.AddGuestToDayAsync(session.Date, guest.Id);

        await ReachNudgeResultAsync(session, skipCount: 1);

        if (await session.Page.Locator(".nudge-modal__result-received").CountAsync() == 0)
            throw new ScreenshotStateUnavailableException("The day has only one recipient, so no recipient can have received the nudge.");
    }

    // Every selected recipient is skipped, so the result view has no received section.
    private static Task ReachNudgeResultNoneSentAsync(ScreenshotSession session) =>
        ReachNudgeResultAsync(session, skipCount: int.MaxValue);

    private static async Task ReachNudgeResultAsync(ScreenshotSession session, int skipCount)
    {
        await ScreenshotRoutes.RespondAsync(session.Page, "POST", "days/[^/]+/nudge", 200, request =>
        {
            using var document = JsonDocument.Parse(request.PostData ?? "{}");
            var recipientIds = document.RootElement
                .EnumerateObject()
                .First(x => string.Equals(x.Name, "recipientHousemateIds", StringComparison.OrdinalIgnoreCase))
                .Value
                .EnumerateArray()
                .Select(x => x.GetString())
                .Take(skipCount)
                .ToList();

            // The first skipped recipient has no push subscription and the others turned the nudge type off.
            var skipped = recipientIds.Select((x, index) => new
            {
                recipientHousemateId = x,
                reason = index == 0 ? "PUSH_NOT_ENABLED" : "TYPE_DISABLED",
            });

            return JsonSerializer.Serialize(new { failures = Array.Empty<object>(), skipped });
        });

        await ReachNudgeDefaultAsync(session);

        // Every recipient is selected, so the answer decides who received the nudge.
        var chips = session.Page.Locator(".nudge-modal__recipient-chip");
        for (var index = 0; index < await chips.CountAsync(); index++)
        {
            if (await chips.Nth(index).GetAttributeAsync("aria-pressed") != "true")
                await chips.Nth(index).ClickAsync();
        }

        await session.Page.Locator(".nudge-modal__send-btn").ClickAsync();
        await session.Page.Locator(".nudge-modal__result").WaitForAsync();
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

    // Switching the language reloads the app, which opens the dialog again by itself in Dutch.
    private static async Task ReachSettingsLocaleNlAsync(ScreenshotSession session)
    {
        await ReachSettingsDefaultAsync(session);
        await session.Page.EvaluateAsync("sessionStorage.setItem('keepLocale', '1')");
        await session.Page.Locator(".settings-modal__body .locale-btn", new PageLocatorOptions { HasTextString = "NL" }).ClickAsync();
        await session.Page.Locator(ModalScenarios.DialogSelector).WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Detached });
        await session.Page.WaitForLoadStateAsync(LoadState.Load);
        await session.Page.Locator(".settings-modal__body .locale-btn--active", new PageLocatorOptions { HasTextString = "NL" }).WaitForAsync();
    }

    // The version line sits in the Settings dialog on the phone only. On the desktop the sidebar shows the link instead.
    private static async Task ReachSettingsVersionLinkAsync(ScreenshotSession session)
    {
        if (session.Device != DeviceType.Phone)
            throw new ScreenshotStateUnavailableException("The Settings dialog shows the version link on the phone only.");

        await ReachSettingsDefaultAsync(session);
        await session.Page.Locator(".settings-modal__version .version-link").WaitForAsync();
    }

    // The sidebar, with the version link between the avatar and the settings button, exists on the desktop only.
    private static async Task ReachSidebarVersionLinkAsync(ScreenshotSession session)
    {
        if (session.Device != DeviceType.Desktop)
            throw new ScreenshotStateUnavailableException("The sidebar with the version link shows on the desktop only.");

        await session.GotoDayPlanAsync();
        await session.Page.Locator(".sidebar__bottom-row .version-link").WaitForAsync();
    }

    // The desktop opens the notes with the sidebar link, the phone with the link in the Settings dialog.
    // The shipped file grows with every release, so the state serves fixed notes and every set shows the same list.
    private static async Task ReachReleaseNotesViewAsync(ScreenshotSession session)
    {
        await session.Page.RouteAsync("**/release-notes.json", route => route.FulfillAsync(new RouteFulfillOptions
        {
            Status = 200,
            ContentType = "application/json",
            Body = FixedReleaseNotes,
        }));
        await session.GotoDayPlanAsync();

        if (session.Device == DeviceType.Desktop)
            await session.Page.Locator(".sidebar__bottom-row .version-link").ClickAsync();
        else
        {
            await OpenSettingsDialogAsync(session);
            await session.Page.Locator(".settings-modal__version .version-link").ClickAsync();
        }

        await session.WaitForDialogAsync();
        await session.Page.Locator(".release-notes__entry").First.WaitForAsync();
    }

    // The view lists releases whose notes have details. All toggles start collapsed, so one click expands a single note.
    private static async Task ReachReleaseNotesViewDetailsAsync(ScreenshotSession session)
    {
        await WhatsNewSetup.RouteReleaseNotesAsync(session.Page);
        await session.GotoDayPlanAsync();
        await OpenReleaseNotesAsync(session);

        var firstToggle = session.Page.Locator(".release-notes__toggle").First;
        await firstToggle.ClickAsync();
        await session.Page.Locator(".release-notes__toggle[aria-expanded='true']").WaitForAsync();
    }

    // The app reports a Production_Version and the stored version is older, so the modal opens after the day plan has rendered.
    // The report is answered here, so the capture never changes the stored version of the seeded housemate.
    private static async Task ReachWhatsNewDefaultAsync(ScreenshotSession session)
    {
        await WhatsNewSetup.RouteAsync(session.Page);
        await ScreenshotRoutes.RespondAsync(session.Page, "PUT", "housemates/version", 200, $$"""{"previousVersion":"{{WhatsNewSetup.StoredVersion}}"}""");
        await session.GotoDayPlanAsync();
        await session.WaitForDialogAsync();
        await session.Page.Locator(".release-notes__entry").First.WaitForAsync();
    }

    private static async Task ReachWhatsNewPreviousShownAsync(ScreenshotSession session)
    {
        await ReachWhatsNewDefaultAsync(session);
        await session.Page.Locator(".release-notes__previous").ClickAsync();
        await session.Page.GetByText(WhatsNewSetup.PreviousNoteText).WaitForAsync();
    }

    // The desktop opens the notes with the sidebar link, the phone with the link in the Settings dialog.
    private static async Task OpenReleaseNotesAsync(ScreenshotSession session)
    {
        if (session.Device == DeviceType.Desktop)
            await session.Page.Locator(".sidebar__bottom-row .version-link").ClickAsync();
        else
        {
            await OpenSettingsDialogAsync(session);
            await session.Page.Locator(".settings-modal__version .version-link").ClickAsync();
        }

        await session.WaitForDialogAsync();
        await session.Page.Locator(".release-notes__entry").First.WaitForAsync();
    }

    internal static async Task OpenSettingsDialogAsync(ScreenshotSession session)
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
