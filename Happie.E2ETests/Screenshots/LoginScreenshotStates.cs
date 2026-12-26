using Happie.E2ETests.Infrastructure;

namespace Happie.E2ETests.Screenshots;

/// <summary>The drivers of the LoginPage states.</summary>
public static class LoginScreenshotStates
{
    private const string PasswordSelector = "input[type='password']";

    public static IReadOnlyDictionary<string, Func<ScreenshotSession, Task>> Drivers { get; } = new Dictionary<string, Func<ScreenshotSession, Task>>
    {
        ["login-default"] = ReachDefaultAsync,
        ["login-password-error"] = ReachPasswordErrorAsync,
        ["login-housemate-selection"] = ReachHousemateSelectionAsync,
        ["login-network-error"] = ReachNetworkErrorAsync,
        ["login-offline-error"] = ReachOfflineErrorAsync,
        ["login-submitting"] = ReachSubmittingAsync,
        ["login-locale-nl"] = ReachLocaleNlAsync,
    };

    // The request fails before the API answers, so the page shows the network message.
    private static async Task ReachNetworkErrorAsync(ScreenshotSession session)
    {
        await ScreenshotRoutes.AbortAsync(session.Page, "POST", "auth/login");
        await OpenLoginAsync(session);
        await EnterPasswordAsync(session, HappieAppFixture.HouseholdPassword);
        await session.Page.Locator(".login-btn").ClickAsync();
        await session.Page.Locator("p[role='alert']").WaitForAsync();
    }

    // The page knows that the connection is gone and does not send the request.
    private static async Task ReachOfflineErrorAsync(ScreenshotSession session)
    {
        await OpenLoginAsync(session);
        await EnterPasswordAsync(session, HappieAppFixture.HouseholdPassword);
        await session.Page.Context.SetOfflineAsync(true);

        // The page reads the connection state from the offline event, which arrives a moment later.
        await session.Page.WaitForTimeoutAsync(500);
        await session.Page.Locator(".login-btn").ClickAsync();
        await session.Page.GetByText("This action requires an internet connection.").WaitForAsync();
    }

    // The login request is held, so the button stays disabled.
    private static async Task ReachSubmittingAsync(ScreenshotSession session)
    {
        var release = await ScreenshotRoutes.HoldAsync(session.Page, "POST", "auth/login");
        session.RunAfterCapture(() =>
        {
            release.TrySetResult();
            return Task.CompletedTask;
        });

        await OpenLoginAsync(session);
        await EnterPasswordAsync(session, HappieAppFixture.HouseholdPassword);
        await session.Page.Locator(".login-btn").ClickAsync();
        await session.Page.Locator(".login-btn[disabled]").WaitForAsync();
    }

    // The language buttons reload the page in the other language.
    private static async Task ReachLocaleNlAsync(ScreenshotSession session)
    {
        await OpenLoginAsync(session);
        await session.Page.EvaluateAsync("sessionStorage.setItem('keepLocale', '1')");
        await session.Page.Locator(".login-locale-toggle .locale-btn", new() { HasTextString = "NL" }).ClickAsync();
        await session.Page.Locator(".login-locale-toggle .locale-btn--active", new() { HasTextString = "NL" }).WaitForAsync();
        await session.Page.Locator(PasswordSelector).WaitForAsync();
    }

    private static async Task ReachDefaultAsync(ScreenshotSession session)
    {
        await OpenLoginAsync(session);
    }

    private static async Task ReachPasswordErrorAsync(ScreenshotSession session)
    {
        await OpenLoginAsync(session);
        await EnterPasswordAsync(session, "not-the-password");
        await session.Page.Locator(".login-btn").ClickAsync();
        await session.Page.Locator("p[role='alert']").WaitForAsync();
    }

    private static async Task ReachHousemateSelectionAsync(ScreenshotSession session)
    {
        await OpenLoginAsync(session);
        await EnterPasswordAsync(session, HappieAppFixture.HouseholdPassword);
        await session.Page.Locator(".login-btn").ClickAsync();
        await session.Page.Locator(".housemate-list").WaitForAsync();
    }

    // The password field binds on change, so leaving the field makes the typed value count before the form submits.
    private static async Task EnterPasswordAsync(ScreenshotSession session, string password)
    {
        var field = session.Page.Locator(PasswordSelector);
        await field.FillAsync(password);
        await field.PressAsync("Tab");
    }

    private static async Task OpenLoginAsync(ScreenshotSession session)
    {
        await session.Page.GotoAsync("/");
        await session.Page.Locator(PasswordSelector).WaitForAsync();
    }
}
