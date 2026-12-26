using Happie.E2ETests.Infrastructure;

using Microsoft.Playwright;

namespace Happie.E2ETests.Screenshots;

/// <summary>The drivers of the SavedDishesPage states. The page has no rename input: editing a dish opens its details page.</summary>
public static class SavedDishesScreenshotStates
{
    public static IReadOnlyDictionary<string, Func<ScreenshotSession, Task>> Drivers { get; } = new Dictionary<string, Func<ScreenshotSession, Task>>
    {
        ["saved-dishes-default"] = ReachDefaultAsync,
        ["saved-dishes-add-form"] = ReachAddFormAsync,
        ["saved-dishes-empty"] = ReachEmptyAsync,
        ["saved-dishes-offline"] = ReachOfflineAsync,
        ["saved-dishes-load-error"] = ReachLoadErrorAsync,
        ["saved-dishes-suggestions"] = ReachSuggestionsAsync,
    };

    // The suggestions come from the free text dishes of all days, which differ per run. A fixed answer keeps the picture the same.
    private static async Task ReachSuggestionsAsync(ScreenshotSession session)
    {
        const string suggestions = """[{"description":"Lasagna with a green salad"},{"description":"Pea soup with sausage"},{"description":"Tacos"}]""";

        await ScreenshotRoutes.RespondAsync(session.Page, "GET", "saved-dishes/suggestions", 200, suggestions);
        await OpenAsync(session);
        await session.Page.Locator(".saved-dishes-page__suggestion-btn").First.WaitForAsync();
    }

    private static Task ReachDefaultAsync(ScreenshotSession session) =>
        OpenAsync(session);

    private static async Task ReachAddFormAsync(ScreenshotSession session)
    {
        await OpenAsync(session);
        await session.Page.Locator("button[aria-label='Add dish']").ClickAsync();
        await session.Page.Locator("input[aria-label='New dish name']").FillAsync("Vegetable curry");
    }

    private static async Task ReachEmptyAsync(ScreenshotSession session)
    {
        await ScreenshotRoutes.RespondAsync(session.Page, "GET", "saved-dishes", 200, "[]");
        await session.Page.GotoAsync("/saved-dishes");
        await session.Page.Locator(".saved-dishes-page__list").WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Attached });
        await session.Page.Locator(".saved-dishes-page__info").WaitForAsync();
    }

    private static async Task ReachOfflineAsync(ScreenshotSession session)
    {
        await OpenAsync(session);
        await session.Page.Context.SetOfflineAsync(true);

        // The page reads the connection when it renders, so it is opened again with the navigation links, which needs no network.
        await session.Page.Locator("a[href='/housemates'], button[aria-label='Housemates'] >> visible=true").First.ClickAsync();
        await session.Page.Locator(".housemates-page").WaitForAsync();
        await session.Page.Locator("a[href='/saved-dishes'], button[aria-label='Saved Dishes'] >> visible=true").First.ClickAsync();
        await session.Page.Locator(".saved-dishes-page__offline-banner").WaitForAsync();
    }

    private static async Task ReachLoadErrorAsync(ScreenshotSession session)
    {
        await ScreenshotRoutes.RespondAsync(session.Page, "GET", "saved-dishes", 500);
        await session.Page.GotoAsync("/saved-dishes");
        await session.Page.Locator("p[role='alert']").WaitForAsync();
    }

    private static async Task OpenAsync(ScreenshotSession session)
    {
        await session.Page.GotoAsync("/saved-dishes");
        await session.Page.Locator($"button[aria-label='Delete {HappieAppFixture.SavedDishPrefix} 01']").WaitForAsync();
    }
}
