using Happie.E2ETests.Infrastructure;
using Microsoft.Playwright;

namespace Happie.E2ETests.Screenshots;

/// <summary>
/// The drivers of the public dish states: the panel, the page, the variant picker, the preview, the compare dialog and the dialogs of the copy flow.
/// The data comes from <see cref="ScreenshotPublicDishSeed"/>.
/// </summary>
public static class PublicDishesScreenshotStates
{
    // The panel asks for five entries and the page for twenty. The query string is part of the route pattern, so the patterns match one request each.
    private const string PanelListPattern = @"saved-dishes/public\?pageSize=5";
    private const string PageListPattern = @"saved-dishes/public\?pageSize=20";
    private const string VariantsPattern = "saved-dishes/public/[^/]+/variants";

    // A fixed list answer for the panel without the Show all link.
    private const string ThreeEntries = """
        {"items":[
            {"familyId":"00000000-0000-0000-0000-0000000000a1","description":"Lasagna","householdCount":3,"lastChangedAt":"2026-02-20T12:00:00+00:00"},
            {"familyId":"00000000-0000-0000-0000-0000000000a2","description":"Chicken tikka masala","householdCount":2,"lastChangedAt":"2026-02-19T12:00:00+00:00"},
            {"familyId":"00000000-0000-0000-0000-0000000000a3","description":"Pea soup","householdCount":1,"lastChangedAt":"2026-02-18T12:00:00+00:00"}
        ],"nextPageToken":null}
        """;

    public static IReadOnlyDictionary<string, Func<ScreenshotSession, Task>> Drivers { get; } = new Dictionary<string, Func<ScreenshotSession, Task>>
    {
        ["public-dishes-panel-entries"] = ReachPanelEntriesAsync,
        ["public-dishes-panel-show-all"] = ReachPanelShowAllAsync,
        ["public-dishes-page-default"] = ReachPageDefaultAsync,
        ["public-dishes-page-search-empty"] = ReachPageSearchEmptyAsync,
        ["public-dishes-page-load-error"] = ReachPageLoadErrorAsync,
        ["dish-variant-picker-default"] = ReachVariantPickerAsync,
        ["dish-preview-modal-default"] = ReachPreviewAsync,
        ["dish-variant-picker-compare"] = ReachComparePickerAsync,
        ["dish-compare-modal-default"] = ReachCompareAsync,
        ["dish-compare-modal-removed-item"] = ReachCompareRemovedItemAsync,
        ["dish-compare-modal-save-as-new"] = ReachCompareSaveAsNewPromptAsync,
        ["dish-compare-modal-saved"] = ReachCompareSavedAsync,
        ["dish-compare-modal-replace-confirm"] = ReachCompareReplaceConfirmAsync,
        ["public-dish-copy-flow-prompt"] = ReachCopyPromptAsync,
        ["public-dish-copy-flow-notice"] = ReachCopyNoticeAsync,
    };

    private static async Task ReachPanelEntriesAsync(ScreenshotSession session)
    {
        await ScreenshotRoutes.RespondAsync(session.Page, "GET", PanelListPattern, 200, ThreeEntries);
        await OpenPanelAsync(session);
    }

    private static Task ReachPanelShowAllAsync(ScreenshotSession session) =>
        OpenPanelAsync(session);

    private static async Task ReachPageDefaultAsync(ScreenshotSession session)
    {
        await OpenPageAsync(session);
    }

    private static async Task ReachPageSearchEmptyAsync(ScreenshotSession session)
    {
        await OpenPageAsync(session);
        await session.Page.Locator(".public-dishes-page__search").FillAsync("no such dish");
        await session.Page.Locator(".public-dishes-page__message").WaitForAsync();
    }

    private static async Task ReachPageLoadErrorAsync(ScreenshotSession session)
    {
        await ScreenshotRoutes.RespondAsync(session.Page, "GET", PageListPattern, 500);
        await session.Page.GotoAsync("/public-dishes");
        await session.WaitForPushBannerAsync();
        await session.Page.Locator(".public-dishes-page__message[role='alert']").WaitForAsync();
    }

    private static async Task ReachVariantPickerAsync(ScreenshotSession session)
    {
        await OpenPageAsync(session);
        await OpenEntryAsync(session, ScreenshotPublicDishSeed.PumpkinSoupName);
        await session.Page.Locator(".dish-variant-picker__card").Nth(1).WaitForAsync();
    }

    private static async Task ReachPreviewAsync(ScreenshotSession session)
    {
        await OpenPageAsync(session);
        await OpenEntryAsync(session, ScreenshotPublicDishSeed.ChiliName);
        await session.Page.Locator(".dish-preview__ingredients").First.WaitForAsync();
    }

    // The dish has two differing versions in other households, so the compare flow starts with the picker. Confirming the first card opens the compare modal.
    private static async Task ReachCompareAsync(ScreenshotSession session)
    {
        await ReachComparePickerAsync(session);
        await session.Page.Locator($"{ModalScenarios.DialogSelector} .modal-btn--primary").ClickAsync();
        // The column titles are hidden on the phone, so the wait is for the first section.
        await session.Page.Locator(".dish-compare__section").First.WaitForAsync();
    }

    // The compare modal scrolled to the first ingredient of the own version that the other version does not have.
    private static async Task ReachCompareRemovedItemAsync(ScreenshotSession session)
    {
        await ReachCompareAsync(session);
        await session.Page.Locator(".dish-compare__badge").First.ScrollIntoViewIfNeededAsync();
        await session.Page.Locator(".dish-compare__take-over", new PageLocatorOptions { HasTextString = "Remove" }).First.WaitForAsync();
    }

    // The Compare item sits in the overflow menu of the title panel, so the menu is opened first.
    private static async Task ReachComparePickerAsync(ScreenshotSession session)
    {
        await DishDetailsScreenshotStates.LoadDishWithDifferingVariantsAsync(session);
        await DishDetailsScreenshotStates.OpenTitleMenuAsync(session);
        await session.Page.Locator(".dish-details-page__compare-btn").ClickAsync();
        await session.Page.Locator(".dish-variant-picker__card").Nth(1).WaitForAsync();
    }

    // Their version differs from the own one, and the household already has a dish with their description, so Save as new dish asks for another description.
    private static async Task ReachCompareSaveAsNewPromptAsync(ScreenshotSession session)
    {
        await ReachCompareAsync(session);
        await session.Page.Locator(".dish-compare__save-new").ClickAsync();
        await session.Page.Locator(".dish-compare__prompt-input").WaitForAsync();
    }

    // Taking over the first difference saves it right away, and the Saved status line appears under the note.
    private static async Task ReachCompareSavedAsync(ScreenshotSession session)
    {
        await ReachCompareAsync(session);
        await session.Page.Locator(".dish-compare__take-over").First.ClickAsync();
        await session.Page.Locator(".dish-compare__saved").WaitForAsync();
    }

    // The Replace button of the footer asks for confirmation in a second dialog on top of the compare dialog.
    private static async Task ReachCompareReplaceConfirmAsync(ScreenshotSession session)
    {
        await ReachCompareAsync(session);
        await session.Page.Locator(".dish-compare__footer .modal-btn--primary").ClickAsync();
        await session.Page.Locator(ModalScenarios.DialogSelector).Nth(1).WaitForAsync();
    }

    // The household has a dish called Fish and chips, so copying that family asks for another description.
    private static async Task ReachCopyPromptAsync(ScreenshotSession session)
    {
        await OpenPageAsync(session);
        await OpenEntryAsync(session, ScreenshotPublicDishSeed.FishAndChipsName);
        await session.Page.Locator(".dish-preview__description").WaitForAsync();
        await session.Page.Locator($"{ModalScenarios.DialogSelector} .modal-btn--primary").ClickAsync();
        await session.Page.Locator(".public-dish-copy-flow__input").WaitForAsync();
    }

    // The versions of the family cannot be loaded, so the flow ends with a notice.
    private static async Task ReachCopyNoticeAsync(ScreenshotSession session)
    {
        await ScreenshotRoutes.RespondAsync(session.Page, "GET", VariantsPattern, 404);
        await OpenPageAsync(session);
        await OpenEntryAsync(session, ScreenshotPublicDishSeed.ChiliName);
        await session.Page.Locator(".public-dish-copy-flow__message[role='alert']").WaitForAsync();
    }

    // Opens the saved dishes page and scrolls the panel into view, because the 25 saved dishes push it below the first screen.
    private static async Task OpenPanelAsync(ScreenshotSession session)
    {
        await session.Page.GotoAsync("/saved-dishes");
        await session.WaitForPushBannerAsync();
        await session.Page.Locator($"button[aria-label='Delete {HappieAppFixture.SavedDishPrefix} 01']").WaitForAsync();
        await session.Page.Locator(".public-dishes-panel__item").First.WaitForAsync();
        await session.Page.Locator(".public-dishes-panel").ScrollIntoViewIfNeededAsync();
    }

    private static async Task OpenPageAsync(ScreenshotSession session)
    {
        await session.Page.GotoAsync("/public-dishes");
        await session.WaitForPushBannerAsync();
        await session.Page.Locator(".public-dishes-page__item").First.WaitForAsync();
    }

    private static Task OpenEntryAsync(ScreenshotSession session, string description) =>
        session.Page.Locator(".public-dish-entry", new PageLocatorOptions { HasTextString = description }).First.ClickAsync();
}
