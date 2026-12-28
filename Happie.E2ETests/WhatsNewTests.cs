using Azure.Data.Tables;
using Happie.E2ETests.Infrastructure;
using Microsoft.Playwright;

namespace Happie.E2ETests;

// Every test signs in as its own housemate, whose stored version is older than the version under test. The tests run alone,
// because that housemate shows up for a moment in the lists of the other tests.
public class WhatsNewTests : E2ETestBase, IAsyncDisposable
{
    private const string DialogTitleSelector = ".modal-shell__title";
    private const string ToggleSelector = ".release-notes__toggle";
    private const string ExpandedToggleSelector = ".release-notes__toggle[aria-expanded='true']";
    private const string DetailsSelector = ".release-notes__details";
    private const string PreviousButtonSelector = ".release-notes__previous";
    private const string VersionHeadingSelector = ".release-notes__version";
    private const string DesktopHintSelector = ".whats-new__hint-text--desktop";
    private const string MobileHintSelector = ".whats-new__hint-text--mobile";

    // A viewport height at which the three new releases do not fit in the dialog.
    private const int ShortViewportHeight = 480;

    private readonly TableClient _housematesClient = new(HappieAppFixture.StorageConnectionString, "Housemates");
    private readonly List<string> _housemateIds = [];

    public WhatsNewTests(HappieAppFixture fixture) : base(fixture)
    {
    }

    async ValueTask IAsyncDisposable.DisposeAsync()
    {
        await DisposeAsync();

        foreach (var housemateId in _housemateIds)
            await _housematesClient.DeleteEntityAsync(HappieAppFixture.HouseholdId, housemateId);
    }

    [Theory(DisableParallelization = true)]
    [InlineData(DeviceType.Phone)]
    [InlineData(DeviceType.Desktop)]
    public async Task SessionStart_DayPlanOpenedDirectly_OpensModalAndStoresCurrentVersion(DeviceType device)
    {
        // Arrange.
        var (page, housemateId) = await NewWhatsNewPageAsync(device);

        // Act.
        await page.GotoAsync(ModalScenarios.DayPlanPath);
        await page.Locator(ModalScenarios.DialogSelector).WaitForAsync();

        // Assert.
        var storedVersion = await WaitForStoredVersionAsync(housemateId, WhatsNewSetup.CurrentVersion);
        Assert.Equal(WhatsNewSetup.CurrentVersion, storedVersion);
        Assert.Equal("What's new", await page.Locator(DialogTitleSelector).InnerTextAsync());
    }

    [Fact(DisableParallelization = true)]
    public async Task SessionStart_ReloadOnCalendar_ReportsVersionAgainAndOpensModal()
    {
        // Arrange.
        var (page, housemateId) = await NewWhatsNewPageAsync(DeviceType.Desktop);
        await page.GotoAsync("/calendar");
        await page.Locator(ModalScenarios.DialogSelector).WaitForAsync();
        await WaitForStoredVersionAsync(housemateId, WhatsNewSetup.CurrentVersion);
        await SetStoredVersionAsync(housemateId, WhatsNewSetup.StoredVersion);

        // Act.
        await page.ReloadAsync();
        await page.Locator(ModalScenarios.DialogSelector).WaitForAsync();

        // Assert.
        var storedVersion = await WaitForStoredVersionAsync(housemateId, WhatsNewSetup.CurrentVersion);
        Assert.Equal(WhatsNewSetup.CurrentVersion, storedVersion);
    }

    [Theory(DisableParallelization = true)]
    [InlineData(DeviceType.Phone)]
    [InlineData(DeviceType.Desktop)]
    public async Task WhatsNewView_Opened_ExpandsDetailsOfNewNotesOnly(DeviceType device)
    {
        // Arrange.
        var (page, _) = await NewWhatsNewPageAsync(device);

        // Act.
        await OpenWhatsNewAsync(page);

        // Assert.
        var dialog = page.Locator(ModalScenarios.DialogSelector);
        var expectedCounts = new[] { 3, 3, 3 };
        var actualCounts = new[]
        {
            await dialog.Locator(ToggleSelector).CountAsync(),
            await dialog.Locator(ExpandedToggleSelector).CountAsync(),
            await dialog.Locator(DetailsSelector).CountAsync(),
        };
        Assert.Equal(expectedCounts, actualCounts);
    }

    [Theory(DisableParallelization = true)]
    [InlineData(DeviceType.Phone)]
    [InlineData(DeviceType.Desktop)]
    public async Task WhatsNewView_PreviousVersionsButton_ShowsOlderReleasesCollapsedAndRemovesButton(DeviceType device)
    {
        // Arrange.
        var (page, _) = await NewWhatsNewPageAsync(device);
        await OpenWhatsNewAsync(page);
        var dialog = page.Locator(ModalScenarios.DialogSelector);
        var headingsBefore = await dialog.Locator(VersionHeadingSelector).CountAsync();

        // Act.
        await dialog.Locator(PreviousButtonSelector).ClickAsync();
        await dialog.GetByText(WhatsNewSetup.PreviousNoteText).WaitForAsync();

        // Assert.
        var expectedState = new[] { 3, 5, 3, 0 };
        var actualState = new[]
        {
            headingsBefore,
            await dialog.Locator(VersionHeadingSelector).CountAsync(),
            await dialog.Locator(ExpandedToggleSelector).CountAsync(),
            await dialog.Locator(PreviousButtonSelector).CountAsync(),
        };
        Assert.Equal(expectedState, actualState);
    }

    [Theory(DisableParallelization = true)]
    [InlineData(DeviceType.Phone, true)]
    [InlineData(DeviceType.Desktop, false)]
    public async Task WhatsNewView_Opened_ShowsOnlyTheHintOfTheLayout(DeviceType device, bool isMobileHintVisible)
    {
        // Arrange.
        var (page, _) = await NewWhatsNewPageAsync(device);

        // Act.
        await OpenWhatsNewAsync(page);

        // Assert.
        var expectedVisibility = new[] { !isMobileHintVisible, isMobileHintVisible };
        var actualVisibility = new[]
        {
            await page.Locator(DesktopHintSelector).IsVisibleAsync(),
            await page.Locator(MobileHintSelector).IsVisibleAsync(),
        };
        Assert.Equal(expectedVisibility, actualVisibility);
    }

    [Theory(DisableParallelization = true)]
    [InlineData(DeviceType.Phone)]
    [InlineData(DeviceType.Desktop)]
    public async Task WhatsNewView_BodyScrolled_KeepsFooterVisible(DeviceType device)
    {
        // Arrange.
        var (page, _) = await NewWhatsNewPageAsync(device, ShortViewportHeight);
        await OpenWhatsNewAsync(page);
        var bodyOverflows = await page.EvaluateAsync<bool>(
            $"(() => {{ const body = document.querySelector('{ModalScenarios.BodySelector}'); return body.scrollHeight > body.clientHeight; }})()");
        var footerBefore = await GetBoundingBoxAsync(page, ModalScenarios.FooterSelector);

        // Act.
        await page.EvaluateAsync($"document.querySelector('{ModalScenarios.BodySelector}').scrollTop = 100000");
        await page.WaitForFunctionAsync($"document.querySelector('{ModalScenarios.BodySelector}').scrollTop > 0");
        var footerAfter = await GetBoundingBoxAsync(page, ModalScenarios.FooterSelector);

        // Assert.
        var isFooterInView = footerAfter.Y >= 0 && footerAfter.Y + footerAfter.Height <= ShortViewportHeight;
        var isFooterInPlace = Math.Abs(footerAfter.Y - footerBefore.Y) < 1;
        Assert.Equal([true, true, true], [bodyOverflows, isFooterInView, isFooterInPlace]);
    }

    // Opens the dialog with the day plan, which any signed-in page start does, and waits until the notes are rendered.
    private static async Task OpenWhatsNewAsync(IPage page)
    {
        await page.GotoAsync(ModalScenarios.DayPlanPath);
        await page.Locator(ModalScenarios.DialogSelector).WaitForAsync();
        await page.Locator(".release-notes__entry").First.WaitForAsync();
    }

    // Opens a page that is signed in as a new housemate with the old stored version and sees the version under test.
    private async Task<(IPage Page, string HousemateId)> NewWhatsNewPageAsync(DeviceType device, int? height = null)
    {
        var housemateId = Guid.NewGuid().ToString();
        _housemateIds.Add(housemateId);

        await _housematesClient.UpsertEntityAsync(new TableEntity(HappieAppFixture.HouseholdId, housemateId)
        {
            ["Name"] = $"WhatsNew {housemateId[..8]}",
            ["Color"] = "#43A047",
            ["IsDeleted"] = false,
            ["AppVersion"] = WhatsNewSetup.StoredVersion,
        });

        var page = await NewPageAsync(device, height);

        // Runs after the login script of the fixture, so the stored housemate is the new one.
        await page.Context.AddInitScriptAsync(
            $"localStorage.setItem('activeHousemateId', '{housemateId}'); localStorage.setItem('activeHousemateName', 'WhatsNew');");
        await WhatsNewSetup.RouteAsync(page);

        return (page, housemateId);
    }

    private async Task SetStoredVersionAsync(string housemateId, string version)
    {
        var entity = (await _housematesClient.GetEntityAsync<TableEntity>(HappieAppFixture.HouseholdId, housemateId)).Value;
        entity["AppVersion"] = version;
        await _housematesClient.UpdateEntityAsync(entity, entity.ETag, TableUpdateMode.Replace);
    }

    // The report runs in the background, so the stored version changes shortly after the page has loaded.
    private async Task<string?> WaitForStoredVersionAsync(string housemateId, string expectedVersion)
    {
        var deadline = DateTime.UtcNow.AddSeconds(15);
        string? storedVersion = null;

        while (DateTime.UtcNow < deadline)
        {
            var entity = (await _housematesClient.GetEntityAsync<TableEntity>(HappieAppFixture.HouseholdId, housemateId)).Value;
            storedVersion = entity.GetString("AppVersion");

            if (storedVersion == expectedVersion)
                break;

            await Task.Delay(200);
        }

        return storedVersion;
    }
}
