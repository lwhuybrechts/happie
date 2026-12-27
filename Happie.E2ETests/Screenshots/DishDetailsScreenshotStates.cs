using Happie.E2ETests.Infrastructure;
using Microsoft.Playwright;

namespace Happie.E2ETests.Screenshots;

/// <summary>
/// The drivers of the DishDetailsPage states and of its panels: SummaryPanel, IngredientsPanel and InstructionsPanel.
/// A failing load shows the empty state of each panel, so there are no load error states. Saving states are reached with a failing request,
/// because a successful save would change the recipe that the other states show.
/// </summary>
public static class DishDetailsScreenshotStates
{
    public static IReadOnlyDictionary<string, Func<ScreenshotSession, Task>> Drivers { get; } = new Dictionary<string, Func<ScreenshotSession, Task>>
    {
        ["dish-details-empty"] = ReachEmptyAsync,
        ["dish-details-populated"] = ReachPopulatedAsync,
        ["dish-details-name-edit"] = ReachNameEditAsync,
        ["dish-details-name-conflict"] = ReachNameConflictAsync,
        ["dish-details-loading"] = ReachLoadingAsync,
        ["dish-details-share-off"] = ReachShareOffAsync,
        ["dish-details-share-on"] = ReachShareOnAsync,
        ["dish-details-duplicate-prompt"] = ReachDuplicatePromptAsync,
        ["dish-details-title-menu"] = ReachTitleMenuAsync,
        ["summary-panel-edit"] = ReachSummaryEditAsync,
        ["summary-panel-save-error"] = ReachSummarySaveErrorAsync,
        ["ingredients-panel-checked"] = ReachIngredientsCheckedAsync,
        ["ingredients-panel-servings-scaled"] = ReachServingsScaledAsync,
        ["ingredients-panel-edit"] = ReachIngredientsEditAsync,
        ["ingredients-panel-save-error"] = ReachIngredientsSaveErrorAsync,
        ["ingredients-panel-check-error"] = ReachIngredientsCheckErrorAsync,
        ["ingredients-panel-overflow-menu"] = ReachIngredientsOverflowMenuAsync,
        ["instructions-panel-edit"] = ReachInstructionsEditAsync,
        ["instructions-panel-save-error"] = ReachInstructionsSaveErrorAsync,
    };

    private static async Task ReachEmptyAsync(ScreenshotSession session)
    {
        var ids = await ScreenshotStatsSeed.EnsureAsync(session.Fixture);

        await session.Page.GotoAsync($"/saved-dishes/{ids.Risotto}");
        await session.Page.Locator(".summary-panel__empty").WaitForAsync();
        await session.Page.Locator(".ingredients-panel__empty").WaitForAsync();
        await session.Page.Locator(".instructions-panel__empty").WaitForAsync();
    }

    private static async Task ReachPopulatedAsync(ScreenshotSession session)
    {
        var ids = await ScreenshotStatsSeed.EnsureAsync(session.Fixture);

        await session.Page.GotoAsync($"/saved-dishes/{ids.Spaghetti}");
        await session.Page.Locator(".summary-panel__text").WaitForAsync();
        await session.Page.Locator(".ingredients-panel__row").First.WaitForAsync();
        await session.Page.Locator(".instructions-panel__item").First.WaitForAsync();
    }

    private static async Task ReachNameEditAsync(ScreenshotSession session)
    {
        await ReachPopulatedAsync(session);
        await OpenTitleMenuAsync(session);
        await session.Page.Locator(".dish-details-page__rename-btn").ClickAsync();
        await session.Page.Locator(".dish-details-page__name-input").WaitForAsync();
    }

    // The name of another saved dish is rejected with a conflict, so nothing changes.
    private static async Task ReachNameConflictAsync(ScreenshotSession session)
    {
        await ReachNameEditAsync(session);
        await session.Page.Locator(".dish-details-page__name-input").FillAsync(ScreenshotStatsSeed.PancakesName);
        await session.Page.Locator(".dish-details-page__icon-btn--confirm").ClickAsync();
        await session.Page.Locator(".dish-details-page__name-error").WaitForAsync();
    }

    // The three recipe requests are held, so every panel shows its loading dots.
    private static async Task ReachLoadingAsync(ScreenshotSession session)
    {
        var ids = await ScreenshotStatsSeed.EnsureAsync(session.Fixture);
        await StatsActions.HoldAsync(session, "saved-dishes/[^/]+/summary", "saved-dishes/[^/]+/ingredients", "saved-dishes/[^/]+/instructions");

        await session.Page.GotoAsync($"/saved-dishes/{ids.Spaghetti}");
        await session.Page.Locator(".summary-panel .loading-delayed").WaitForAsync();
        await session.Page.Locator(".ingredients-panel .loading-delayed").WaitForAsync();
        await session.Page.Locator(".instructions-panel .loading-delayed").WaitForAsync();
    }

    // The dish is not shared, so the switch is off.
    private static async Task ReachShareOffAsync(ScreenshotSession session)
    {
        var ids = await ScreenshotStatsSeed.EnsureAsync(session.Fixture);

        await session.Page.GotoAsync($"/saved-dishes/{ids.Risotto}");
        await session.Page.Locator(".dish-details-page__switch[aria-checked='false']").WaitForAsync();
    }

    // The share request is answered with a fixed body, so the dish stays private in the database and the other states are not affected.
    private static async Task ReachShareOnAsync(ScreenshotSession session)
    {
        var ids = await ScreenshotStatsSeed.EnsureAsync(session.Fixture);
        var body = $$"""{"id":"{{ids.Risotto}}","description":"{{ScreenshotStatsSeed.RisottoName}}","hasContent":false,"isPublic":true,"hasDifferingVariants":false}""";
        await ScreenshotRoutes.RespondAsync(session.Page, "PATCH", "saved-dishes/[^/]+/publish", 200, body);

        await session.Page.GotoAsync($"/saved-dishes/{ids.Risotto}");
        await session.Page.Locator(".dish-details-page__switch[aria-checked='false']").ClickAsync();
        await session.Page.Locator(".dish-details-page__switch[aria-checked='true']").WaitForAsync();
    }

    private static async Task ReachDuplicatePromptAsync(ScreenshotSession session)
    {
        await ReachPopulatedAsync(session);
        await OpenTitleMenuAsync(session);
        await session.Page.Locator(".dish-details-page__duplicate-btn").ClickAsync();
        await session.Page.Locator(".dish-details-page__duplicate-input").WaitForAsync();
    }

    // The dish has differing versions in other households, so the menu shows the Compare item. The menu stays open while the fresh list arrives, and the wait for the item covers that.
    private static async Task ReachTitleMenuAsync(ScreenshotSession session)
    {
        await LoadDishWithDifferingVariantsAsync(session);
        await OpenTitleMenuAsync(session);
        await session.Page.Locator(".dish-details-page__compare-btn").WaitForAsync();
    }

    /// <summary>Opens the details page of Spaghetti bolognese after the saved dishes list is loaded once, because the Compare item belongs to the fresh list.</summary>
    public static async Task LoadDishWithDifferingVariantsAsync(ScreenshotSession session)
    {
        var ids = await ScreenshotStatsSeed.EnsureAsync(session.Fixture);

        await session.Page.RunAndWaitForResponseAsync(
            () => session.Page.GotoAsync("/saved-dishes"),
            response => response.Request.Method == "GET" && response.Url.EndsWith("/api/saved-dishes", StringComparison.OrdinalIgnoreCase));
        await session.WaitForPushBannerAsync();
        await session.Page.Locator($"button[aria-label='Delete {HappieAppFixture.SavedDishPrefix} 01']").WaitForAsync();

        await session.Page.GotoAsync($"/saved-dishes/{ids.Spaghetti}");
        await session.WaitForPushBannerAsync();
        await session.Page.Locator(".dish-details-page__header .overflow-menu__trigger").WaitForAsync();
    }

    /// <summary>Opens the overflow menu in the title panel of the dish details page.</summary>
    public static async Task OpenTitleMenuAsync(ScreenshotSession session)
    {
        await session.Page.Locator(".dish-details-page__header .overflow-menu__trigger").ClickAsync();
        await session.Page.Locator(".dish-details-page__header .overflow-menu__dropdown").WaitForAsync();
    }

    private static async Task ReachSummaryEditAsync(ScreenshotSession session)
    {
        await ReachPopulatedAsync(session);
        await session.Page.Locator(".summary-panel button[aria-label='Edit']").ClickAsync();
        await session.Page.Locator(".summary-panel__textarea").WaitForAsync();
    }

    private static async Task ReachSummarySaveErrorAsync(ScreenshotSession session)
    {
        await ScreenshotRoutes.RespondAsync(session.Page, "PUT", "saved-dishes/[^/]+/summary", 500);
        await ReachSummaryEditAsync(session);
        await session.Page.Locator(".summary-panel__textarea").FillAsync("A classic Italian meat sauce, simmered slowly.");
        await session.Page.Locator(".summary-panel button[aria-label='Confirm']").ClickAsync();
        await session.Page.Locator(".summary-panel__error").WaitForAsync();
    }

    // Ticks two ingredients and unticks them after the capture, because the check state is stored in the database.
    private static async Task ReachIngredientsCheckedAsync(ScreenshotSession session)
    {
        var ids = await ScreenshotStatsSeed.EnsureAsync(session.Fixture);
        session.RunAfterCapture(() => ScreenshotStatsSeed.ResetIngredientChecksAsync(session.Fixture, ids));

        await ReachPopulatedAsync(session);

        var rows = session.Page.Locator(".ingredients-panel__row");
        await session.Page.RunAndWaitForResponseAsync(() => rows.Nth(0).ClickAsync(), x => x.Request.Method == "PUT" && x.Url.Contains("/check"));
        await session.Page.RunAndWaitForResponseAsync(() => rows.Nth(1).ClickAsync(), x => x.Request.Method == "PUT" && x.Url.Contains("/check"));
        await session.Page.Locator(".ingredients-panel__row--checked").Nth(1).WaitForAsync();
    }

    // The amounts of the recipe scale with the number of servings.
    private static async Task ReachServingsScaledAsync(ScreenshotSession session)
    {
        await ReachPopulatedAsync(session);
        await session.Page.Locator("button[aria-label='Increase servings']").ClickAsync();
        await session.Page.Locator("button[aria-label='Increase servings']").ClickAsync();
        await session.Page.Locator(".ingredients-panel__servings", new PageLocatorOptions { HasTextString = "6" }).First.WaitForAsync();
    }

    private static async Task ReachIngredientsEditAsync(ScreenshotSession session)
    {
        await ReachPopulatedAsync(session);
        await session.Page.Locator(".ingredients-panel button[aria-label='Edit']").ClickAsync();
        await session.Page.Locator(".ingredients-panel__name-input").First.WaitForAsync();
    }

    private static async Task ReachIngredientsSaveErrorAsync(ScreenshotSession session)
    {
        await ScreenshotRoutes.RespondAsync(session.Page, "PUT", "saved-dishes/[^/]+/ingredients", 500);
        await ReachIngredientsEditAsync(session);
        await session.Page.Locator(".ingredients-panel__name-input").First.FillAsync("Whole wheat spaghetti");
        await session.Page.Locator(".ingredients-panel button[aria-label='Confirm']").ClickAsync();
        await session.Page.Locator(".ingredients-panel__error").WaitForAsync();
    }

    private static async Task ReachIngredientsCheckErrorAsync(ScreenshotSession session)
    {
        await ScreenshotRoutes.RespondAsync(session.Page, "PUT", "saved-dishes/[^/]+/ingredients/[^/]+/check", 500);
        await ReachPopulatedAsync(session);
        await session.Page.Locator(".ingredients-panel__row").First.ClickAsync();
        await session.Page.Locator(".ingredients-panel__error").WaitForAsync();
    }

    // The rows of the edit form have an overflow menu on the phone. The desktop shows the move and delete buttons instead.
    private static async Task ReachIngredientsOverflowMenuAsync(ScreenshotSession session)
    {
        await ReachIngredientsEditAsync(session);

        var trigger = session.Page.Locator(".ingredients-panel__overflow-actions .overflow-menu__trigger >> visible=true").First;
        if (await trigger.CountAsync() == 0)
            throw new ScreenshotStateUnavailableException("The desktop layout has no overflow menu on the ingredient rows.");

        await trigger.ClickAsync();
        await session.Page.Locator(".overflow-menu__dropdown").WaitForAsync();
    }

    private static async Task ReachInstructionsEditAsync(ScreenshotSession session)
    {
        await ReachPopulatedAsync(session);
        await session.Page.Locator(".instructions-panel button[aria-label='Edit']").ClickAsync();
        await session.Page.Locator(".instructions-panel__textarea").First.WaitForAsync();
    }

    private static async Task ReachInstructionsSaveErrorAsync(ScreenshotSession session)
    {
        await ScreenshotRoutes.RespondAsync(session.Page, "PUT", "saved-dishes/[^/]+/instructions", 500);
        await ReachInstructionsEditAsync(session);
        await session.Page.Locator(".instructions-panel__textarea").First.FillAsync("Fry the onion and the garlic in olive oil until soft and golden.");
        await session.Page.Locator(".instructions-panel button[aria-label='Confirm']").ClickAsync();
        await session.Page.Locator(".instructions-panel__error").WaitForAsync();
    }
}
