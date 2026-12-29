using Happie.E2ETests.Infrastructure;
using Microsoft.Playwright;

namespace Happie.E2ETests;

public class LayoutSwitchModalTests : E2ETestBase
{
    private const string SettingsButtonSelector = "button[aria-label='Open settings']:visible";
    private const string ModalVersionLinkSelector = ".settings-modal__version .version-link";
    private const string ToggleSelector = ".release-notes__toggle";
    private const string ExpandedToggleSelector = ".release-notes__toggle[aria-expanded='true']";
    private const string DetailsSelector = ".release-notes__details";
    private const string PushTypesEntrySelector = ".settings-modal__entry--push-types";

    // The widths on both sides of the 641px layout breakpoint.
    private const int DesktopWidth = 1280;
    private const int PhoneWidth = 390;
    private const int ViewportHeight = 800;

    public LayoutSwitchModalTests(HappieAppFixture fixture) : base(fixture)
    {
    }

    [Fact]
    public async Task Resize_SettingsMainViewOpen_DialogStaysVisible()
    {
        // Arrange.
        var page = await NewPageAsync(DeviceType.Desktop);
        await ModalScenarios.GotoDayPlanAsync(page);
        await OpenSettingsAsync(page);

        // Act.
        var visibleAfterEachResize = await ResizeAcrossBreakpointAsync(page);

        // Assert.
        Assert.All(visibleAfterEachResize, Assert.True);
        Assert.Equal(1, await page.Locator(ModalScenarios.DialogSelector).CountAsync());
        Assert.True(await page.Locator(ModalVersionLinkSelector).IsVisibleAsync());
    }

    [Fact]
    public async Task Resize_ReleaseNotesViewWithExpandedNote_KeepsViewAndExpandedNote()
    {
        // Arrange.
        var page = await NewPageAsync(DeviceType.Desktop);
        await ModalScenarios.GotoDayPlanAsync(page);
        await OpenSettingsAsync(page);
        await page.Locator(ModalVersionLinkSelector).ClickAsync();
        await page.Locator(ToggleSelector).First.ClickAsync();
        await page.Locator(ExpandedToggleSelector).First.WaitForAsync();

        // Act.
        var visibleAfterEachResize = await ResizeAcrossBreakpointAsync(page);

        // Assert.
        Assert.All(visibleAfterEachResize, Assert.True);
        Assert.Equal(1, await page.Locator(ExpandedToggleSelector).CountAsync());
        Assert.True(await page.Locator(DetailsSelector).First.IsVisibleAsync());
    }

    [Fact]
    public async Task Resize_NotificationTypesViewOpen_KeepsViewWithoutSecondPreferencesRequest()
    {
        // Arrange.
        var page = await NewPageAsync(DeviceType.Desktop);
        var preferencesRequestCount = 0;
        page.Request += (_, request) =>
        {
            if (request.Method == "GET" && request.Url.EndsWith("/api/push/preferences", StringComparison.OrdinalIgnoreCase))
                Interlocked.Increment(ref preferencesRequestCount);
        };

        await ModalScenarios.GotoDayPlanAsync(page);
        await OpenSettingsAsync(page);
        await page.Locator(".settings-modal__entry").ClickAsync();
        await page.Locator(PushTypesEntrySelector).ClickAsync();
        await page.Locator(".push-settings__types").WaitForAsync();

        // Act.
        var visibleAfterEachResize = await ResizeAcrossBreakpointAsync(page);

        // Assert.
        Assert.All(visibleAfterEachResize, Assert.True);
        Assert.True(await page.Locator(".push-settings__types").IsVisibleAsync());
        Assert.Equal(1, Volatile.Read(ref preferencesRequestCount));
    }

    [Fact]
    public async Task Resize_NudgeDialogOpen_DialogStaysVisible()
    {
        // Arrange.
        var page = await NewPageAsync(DeviceType.Desktop);
        await ModalScenarios.OpenAsync(page, ModalScenario.Nudge);
        await page.Locator(".nudge-modal__recipient-chip").First.WaitForAsync();

        // Act.
        var visibleAfterEachResize = await ResizeAcrossBreakpointAsync(page);

        // Assert.
        Assert.All(visibleAfterEachResize, Assert.True);
        Assert.True(await page.Locator(".nudge-modal__recipient-chip").First.IsVisibleAsync());
    }

    // Resizes to phone width and back to desktop width, and reports whether the dialog is visible after each step.
    private static async Task<List<bool>> ResizeAcrossBreakpointAsync(IPage page)
    {
        var visibleAfterEachResize = new List<bool>();

        foreach (var width in new[] { PhoneWidth, DesktopWidth })
        {
            await page.SetViewportSizeAsync(width, ViewportHeight);

            // A resize applies the media query at once, so a short wait for the dialog is enough to tell hidden from visible.
            var dialog = page.Locator(ModalScenarios.DialogSelector);
            try
            {
                await dialog.WaitForAsync(new() { State = WaitForSelectorState.Visible, Timeout = 2000 });
            }
            catch (TimeoutException)
            {
            }

            visibleAfterEachResize.Add(await dialog.IsVisibleAsync());
        }

        return visibleAfterEachResize;
    }

    private static async Task OpenSettingsAsync(IPage page)
    {
        await page.Locator(SettingsButtonSelector).First.ClickAsync();
        await page.Locator(ModalScenarios.DialogSelector).WaitForAsync();
    }
}
