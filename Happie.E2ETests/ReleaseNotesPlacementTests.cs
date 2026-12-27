using Happie.E2ETests.Infrastructure;

namespace Happie.E2ETests;

public class ReleaseNotesPlacementTests : E2ETestBase
{
    private const string SettingsButtonSelector = "button[aria-label='Open settings']:visible";
    private const string SidebarVersionLinkSelector = ".sidebar__bottom-row .version-link";
    private const string ModalVersionLineSelector = ".settings-modal__version";
    private const string ModalVersionLinkSelector = ".settings-modal__version .version-link";

    // The allowed difference in pixels between two measured centers, for sub-pixel rounding.
    private const double CenterTolerance = 1.5;

    public ReleaseNotesPlacementTests(HappieAppFixture fixture) : base(fixture)
    {
    }

    [Fact]
    public async Task Sidebar_DesktopViewport_CentersVersionLinkInBottomRow()
    {
        // Arrange.
        var page = await NewPageAsync(DeviceType.Desktop);
        await ModalScenarios.GotoDayPlanAsync(page);
        await page.Locator(SidebarVersionLinkSelector).WaitForAsync();

        // Act.
        var isCenteredBetweenItems = await page.EvaluateAsync<bool>(
            @"(tolerance) => {
                const row = document.querySelector('.sidebar__bottom-row').getBoundingClientRect();
                const link = document.querySelector('.sidebar__bottom-row .version-link').getBoundingClientRect();
                const start = document.querySelector('.sidebar__bottom-start').getBoundingClientRect();
                const end = document.querySelector('.sidebar__bottom-end').getBoundingClientRect();
                const linkCenter = link.left + link.width / 2;
                const rowCenter = row.left + row.width / 2;
                const isBetween = link.left >= start.right && link.right <= end.left;
                return isBetween && Math.abs(linkCenter - rowCenter) <= tolerance;
            }",
            CenterTolerance);

        // Assert.
        Assert.True(isCenteredBetweenItems);
    }

    [Fact]
    public async Task SettingsModal_DesktopViewport_HidesVersionLine()
    {
        // Arrange.
        var page = await NewPageAsync(DeviceType.Desktop);
        await ModalScenarios.GotoDayPlanAsync(page);

        // Act.
        await page.Locator(SettingsButtonSelector).First.ClickAsync();
        await page.Locator(ModalScenarios.DialogSelector).WaitForAsync();

        // Assert.
        Assert.False(await page.Locator(ModalVersionLineSelector).IsVisibleAsync());
    }

    [Fact]
    public async Task SettingsModal_PhoneViewport_ShowsVersionLink()
    {
        // Arrange.
        var page = await NewPageAsync(DeviceType.Phone);
        await ModalScenarios.GotoDayPlanAsync(page);

        // Act.
        await page.Locator(SettingsButtonSelector).First.ClickAsync();
        await page.Locator(ModalScenarios.DialogSelector).WaitForAsync();

        // Assert.
        Assert.True(await page.Locator(ModalVersionLinkSelector).IsVisibleAsync());
    }
}
