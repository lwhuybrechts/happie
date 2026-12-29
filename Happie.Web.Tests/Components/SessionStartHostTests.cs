using System.Text.Json;
using Bunit;
using Happie.Shared.Contracts;
using Happie.Shared.ReleaseNotes;
using Happie.Web.Components;
using Happie.Web.Services;
using Happie.Web.Tests.Helpers;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using RichardSzalay.MockHttp;

namespace Happie.Web.Tests.Components;

public class SessionStartHostTests : BunitContext
{
    private const string PreviousVersion = "1.0.1";
    private const string ReportUrl = "http://localhost/api/housemates/version";

    private readonly RichardSzalay.MockHttp.MockHttpMessageHandler _mockHttp = new();
    private readonly Mock<IConnectivityService> _connectivityServiceMock = new();
    private MockedRequest? _reportRequest;
    private int _releaseNotesLoadCount;

    public SessionStartHostTests()
    {
        this.RegisterSettingsServices();

        _connectivityServiceMock.Setup(x => x.IsOnline).Returns(true);
        SetupReportResponse(PreviousVersion);
        SetupReleaseNotes();

        var httpClient = _mockHttp.ToHttpClient();
        httpClient.BaseAddress = new Uri("http://localhost/api/");
        Services.AddSingleton(httpClient);
        Services.AddSingleton(_connectivityServiceMock.Object);
        Services.AddLogging();
        Services.AddSingleton<VersionTracker>();
        Services.AddSingleton<WhatsNewService>();
    }

    [Fact]
    public async Task Render_SignedInHousemate_ReportsVersionAndChecksReleaseNotes()
    {
        // Arrange.
        await SetupSignedInHousemateAsync();

        // Act.
        var cut = Render<SessionStartHost>();

        // Assert.
        // The dialog only opens when the check found new entries for the reported previous version.
        cut.WaitForAssertion(() => Assert.Equal(
            (1, 1),
            (_mockHttp.GetMatchCount(_reportRequest!), cut.FindAll("[role='dialog']").Count)));
    }

    [Fact]
    public void Render_NoSignedInHousemate_DoesNeitherReportNorCheck()
    {
        // Arrange.
        // No active housemate is set.

        // Act.
        var cut = Render<SessionStartHost>();

        // Assert.
        Assert.Equal(
            (0, 0, 0),
            (_mockHttp.GetMatchCount(_reportRequest!), _releaseNotesLoadCount, cut.FindAll("[role='dialog']").Count));
    }

    [Fact]
    public async Task Render_GuestSession_ReportsButDoesNotCheck()
    {
        // Arrange.
        await SetupSignedInHousemateAsync(isGuest: true);

        // Act.
        var cut = Render<SessionStartHost>();

        // Assert.
        cut.WaitForAssertion(() => Assert.Equal(1, _mockHttp.GetMatchCount(_reportRequest!)));
        Assert.Equal((0, 0), (_releaseNotesLoadCount, cut.FindAll("[role='dialog']").Count));
    }

    [Fact]
    public async Task Render_SecondRender_DoesNotReportAgain()
    {
        // Arrange.
        await SetupSignedInHousemateAsync();
        var cut = Render<SessionStartHost>();
        cut.WaitForAssertion(() => Assert.Single(cut.FindAll("[role='dialog']")));

        // Act.
        cut.Render();

        // Assert.
        Assert.Equal((1, 1), (_mockHttp.GetMatchCount(_reportRequest!), cut.FindAll("[role='dialog']").Count));
    }

    [Fact]
    public async Task Render_PreviousVersionWithNewEntries_OpensModalWithPreviousVersion()
    {
        // Arrange.
        await SetupSignedInHousemateAsync();

        // Act.
        var cut = Render<SessionStartHost>();

        // Assert.
        cut.WaitForAssertion(() => Assert.Equal(
            PreviousVersion,
            cut.FindComponent<SettingsModal>().Instance.WhatsNewSinceVersion));
    }

    [Fact]
    public async Task Click_CloseButton_ClosesModal()
    {
        // Arrange.
        await SetupSignedInHousemateAsync();
        var cut = Render<SessionStartHost>();
        cut.WaitForAssertion(() => Assert.Single(cut.FindAll("[role='dialog']")));

        // Act.
        cut.Find(".modal-shell__footer button").Click();

        // Assert.
        Assert.Equal((0, 0), (cut.FindAll("[role='dialog']").Count, cut.FindComponents<SettingsModal>().Count));
    }

    [Fact]
    public async Task Render_ModalOpen_ShowsOnlyOneDialog()
    {
        // Arrange.
        await SetupSignedInHousemateAsync();

        // Act.
        var cut = Render<SessionStartHost>();

        // Assert.
        cut.WaitForAssertion(() => Assert.Equal(
            (1, 1),
            (cut.FindAll("[role='dialog']").Count, cut.FindComponents<SettingsModal>().Count)));
    }

    [Fact]
    public async Task Render_ReopenMarkSetForGuest_OpensSettingsViewAndClearsMark()
    {
        // Arrange.
        await SetupSignedInHousemateAsync(isGuest: true);
        SetupReopenMark();

        // Act.
        var cut = Render<SessionStartHost>();

        // Assert.
        cut.WaitForAssertion(() => Assert.Single(cut.FindAll("[role='dialog']")));
        Assert.Equal(
            (null, 1, 1),
            (cut.FindComponent<SettingsModal>().Instance.WhatsNewSinceVersion,
                cut.FindAll(".locale-switcher").Count,
                JSInterop.Invocations.Count(x => x.Identifier == "sessionStorage.removeItem")));
    }

    [Fact]
    public async Task Render_ReopenMarkSetWithNewEntries_OpensWhatsNewView()
    {
        // Arrange.
        await SetupSignedInHousemateAsync();
        SetupReopenMark();

        // Act.
        var cut = Render<SessionStartHost>();

        // Assert.
        cut.WaitForAssertion(() => Assert.Equal(
            (PreviousVersion, 1),
            (cut.FindComponent<SettingsModal>().Instance.WhatsNewSinceVersion, cut.FindAll("[role='dialog']").Count)));
    }

    [Fact]
    public async Task Render_NoReopenMarkForGuest_DoesNotOpenModal()
    {
        // Arrange.
        await SetupSignedInHousemateAsync(isGuest: true);

        // Act.
        var cut = Render<SessionStartHost>();

        // Assert.
        cut.WaitForAssertion(() => Assert.Equal(1, _mockHttp.GetMatchCount(_reportRequest!)));
        Assert.Empty(cut.FindAll("[role='dialog']"));
    }

    private void SetupReopenMark()
    {
        JSInterop.Setup<string?>("sessionStorage.getItem", "reopenSettingsAfterLocaleSwitch").SetResult("true");
    }

    private async Task SetupSignedInHousemateAsync(bool isGuest = false)
    {
        var activeHousemateService = Services.GetRequiredService<ActiveHousemateService>();
        await activeHousemateService.SetActiveHousemateAsync(Guid.NewGuid(), "Alice", "#FF0000", isGuest);
    }

    private void SetupReportResponse(string? previousVersion)
    {
        var json = JsonSerializer.Serialize(new ReportVersionResponse(previousVersion));
        _reportRequest = _mockHttp
            .When(HttpMethod.Put, ReportUrl)
            .Respond("application/json", json);
    }

    private void SetupReleaseNotes()
    {
        var file = new ReleaseNotesFile(
            [],
            [new ReleaseNoteEntry("9.0.0", "2026-01-05", [new LocalizedNote("Nieuw", "New")])]);
        this.RegisterReleaseNotesService(() =>
        {
            _releaseNotesLoadCount++;
            return Task.FromResult(file);
        });
    }
}
