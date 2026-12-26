namespace Happie.E2ETests.Screenshots;

/// <summary>The drivers of the HousematesPage states.</summary>
public static class HousematesScreenshotStates
{
    public static IReadOnlyDictionary<string, Func<ScreenshotSession, Task>> Drivers { get; } = new Dictionary<string, Func<ScreenshotSession, Task>>
    {
        ["housemates-default"] = ReachDefaultAsync,
        ["housemates-add-form"] = ReachAddFormAsync,
        ["housemates-rename-form"] = ReachRenameFormAsync,
        ["housemates-overflow-menu"] = ReachOverflowMenuAsync,
        ["housemates-guests-add-form"] = ReachGuestsAddFormAsync,
        ["housemates-guests-rename-form"] = ReachGuestsRenameFormAsync,
        ["housemates-guests-empty"] = ReachGuestsEmptyAsync,
        ["housemates-load-error"] = ReachLoadErrorAsync,
        ["housemates-loading"] = ReachLoadingAsync,
    };

    // The housemates request is held, so the list shows the loading dots.
    private static async Task ReachLoadingAsync(ScreenshotSession session)
    {
        var release = await ScreenshotRoutes.HoldAsync(session.Page, "GET", "housemates");
        session.RunAfterCapture(() =>
        {
            release.TrySetResult();
            return Task.CompletedTask;
        });

        await session.Page.GotoAsync("/housemates");
        await session.Page.Locator(".housemates-page .loading-delayed").First.WaitForAsync();
    }



    private static Task ReachDefaultAsync(ScreenshotSession session) =>
        HousematesActions.OpenAsync(session);

    private static async Task ReachAddFormAsync(ScreenshotSession session)
    {
        await HousematesActions.OpenAsync(session);
        await session.Page.Locator("button[aria-label='Add housemate']").ClickAsync();
        await session.Page.Locator("input[aria-label='New housemate name']").FillAsync("Charlie");
    }

    private static async Task ReachRenameFormAsync(ScreenshotSession session)
    {
        await HousematesActions.OpenAsync(session);
        await session.Page.Locator("button[aria-label='Rename Bob']").ClickAsync();
        await session.Page.Locator("input[aria-label='New name for Bob']").WaitForAsync();
    }

    private static async Task ReachOverflowMenuAsync(ScreenshotSession session)
    {
        await HousematesActions.OpenAsync(session);
        await HousematesActions.OpenMenuAsync(session, "Bob");
    }

    private static async Task ReachGuestsAddFormAsync(ScreenshotSession session)
    {
        await HousematesActions.OpenAsync(session);
        await session.Page.Locator("button[aria-label='Add guest']").ClickAsync();
        await session.Page.Locator("input[aria-label='New guest name']").FillAsync("Charlie");
        await session.Page.Locator("input[aria-label='Password (optional)']").FillAsync("too-short");
        await session.Page.Locator(".housemates-page__hint--invalid").WaitForAsync();
    }

    private static async Task ReachGuestsRenameFormAsync(ScreenshotSession session)
    {
        await HousematesActions.OpenAsync(session);
        await session.Page.Locator($"button[aria-label='Rename {HousematesActions.GuestName}']").ClickAsync();
        await session.Page.Locator($"input[aria-label='New name for {HousematesActions.GuestName}']").WaitForAsync();
    }

    private static async Task ReachGuestsEmptyAsync(ScreenshotSession session)
    {
        await ScreenshotRoutes.RespondAsync(session.Page, "GET", "guests", 200, "[]");
        await HousematesActions.OpenAsync(session, waitForGuests: false);
        await session.Page.Locator(".housemates-page__section-message").WaitForAsync();
    }

    private static async Task ReachLoadErrorAsync(ScreenshotSession session)
    {
        await ScreenshotRoutes.RespondAsync(session.Page, "GET", "housemates", 500);
        await session.Page.GotoAsync("/housemates");
        await session.Page.Locator("p[role='alert']").First.WaitForAsync();
    }
}
