using Happie.E2ETests.Infrastructure;
using Microsoft.Playwright;

namespace Happie.E2ETests.Screenshots;

/// <summary>The navigation and menu clicks on the housemates page that the screenshot states share.</summary>
public static class HousematesActions
{
    /// <summary>The name of the seeded guest the states use.</summary>
    public static readonly string GuestName = $"{HappieAppFixture.GuestPrefix} 01";

    /// <summary>Opens the housemates page and waits until the housemates and, optionally, the guests have loaded.</summary>
    public static async Task OpenAsync(ScreenshotSession session, bool waitForGuests = true)
    {
        await session.Page.GotoAsync("/housemates");
        await GetRow(session, "Bob").WaitForAsync();
        await session.WaitForPushBannerAsync();

        if (waitForGuests)
            await GetRow(session, GuestName).WaitForAsync();

        // The lists show the cache first and then the API answer. A click before the answer arrives scrolls to a row that moves afterwards.
        await session.WaitForQuietApiAsync();
    }

    /// <summary>Returns the list row of a housemate or guest.</summary>
    public static ILocator GetRow(ScreenshotSession session, string name) =>
        session.Page.Locator(".housemates-page__item").Filter(new LocatorFilterOptions { HasText = name });

    /// <summary>Opens the more actions menu of a housemate or guest.</summary>
    public static async Task OpenMenuAsync(ScreenshotSession session, string name)
    {
        await GetRow(session, name).Locator("button[aria-label='More actions']").ClickAsync();
        await session.Page.Locator(".overflow-menu__dropdown").WaitForAsync();
    }

    /// <summary>Opens the more actions menu of a person and clicks its delete item.</summary>
    public static async Task ClickDeleteAsync(ScreenshotSession session, string name)
    {
        await OpenMenuAsync(session, name);
        await session.Page.Locator(".overflow-menu__item--danger").ClickAsync();
        await session.WaitForDialogAsync();
    }
}
