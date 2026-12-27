using System.Globalization;
using Bunit;
using Bunit.TestDoubles;
using Happie.Web.Components;
using Happie.Web.Services;
using Happie.Web.Tests.Helpers;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace Happie.Web.Tests.Components;

public class SettingsButtonTests : BunitContext
{
    public SettingsButtonTests()
    {
        this.RegisterSettingsServicesWithRealLocalization();
        this.RegisterReleaseNotesService();
    }

    [Theory]
    [InlineData("en", "Open settings")]
    [InlineData("nl", "Instellingen openen")]
    public void Render_Locale_HasAccessibleNameInThatLocale(string culture, string expectedName)
    {
        // Arrange.
        SetupCulture(culture);

        // Act.
        var cut = Render<SettingsButton>();

        // Assert.
        Assert.Equal(expectedName, cut.Find("button.settings-btn").GetAttribute("aria-label"));
    }

    [Fact]
    public void Render_Always_DeclaresDialogPopup()
    {
        // Arrange & Act.
        var cut = Render<SettingsButton>();

        // Assert.
        Assert.Equal("dialog", cut.Find("button.settings-btn").GetAttribute("aria-haspopup"));
    }

    [Fact]
    public void Render_Initially_ModalIsClosed()
    {
        // Arrange & Act.
        var cut = Render<SettingsButton>();

        // Assert.
        Assert.Empty(cut.FindAll("[role='dialog']"));
    }

    [Fact]
    public void Click_SettingsButton_OpensModal()
    {
        // Arrange.
        var cut = Render<SettingsButton>();

        // Act.
        cut.Find("button.settings-btn").Click();

        // Assert.
        Assert.Single(cut.FindAll("[role='dialog']"));
    }

    [Fact]
    public void Click_CloseButton_ClosesModalAndKeepsPage()
    {
        // Arrange.
        var navigationManager = Services.GetRequiredService<NavigationManager>();
        navigationManager.NavigateTo("/calendar");
        var historyCount = ((BunitNavigationManager)navigationManager).History.Count;
        var cut = Render<SettingsButton>();
        cut.Find("button.settings-btn").Click();

        // Act.
        cut.Find(".modal-shell__close-btn").Click();

        // Assert.
        Assert.Equal(
            (0, historyCount, "http://localhost/calendar"),
            (cut.FindAll("[role='dialog']").Count, ((BunitNavigationManager)navigationManager).History.Count, navigationManager.Uri));
    }

    [Fact]
    public async Task Render_GuestSession_ShowsButtonAndOpensModal()
    {
        // Arrange.
        JSInterop.Setup<string?>("localStorage.getItem", ActiveHousemateService.RoleStorageKey)
            .SetResult(ActiveHousemateService.GuestRole);
        await Services.GetRequiredService<ActiveHousemateService>().InitializeAsync();
        var cut = Render<SettingsButton>();

        // Act.
        cut.Find("button.settings-btn").Click();

        // Assert.
        Assert.Single(cut.FindAll("[role='dialog']"));
    }

    [Fact]
    public async Task OpenReleaseNotes_Always_OpensDialogOnReleaseNotesView()
    {
        // Arrange.
        var cut = Render<SettingsButton>();

        // Act.
        await cut.InvokeAsync(() => cut.Instance.OpenReleaseNotes());

        // Assert.
        Assert.Equal(
            (1, 1, 0),
            (cut.FindAll("[role='dialog']").Count,
                cut.FindAll(".release-notes").Count,
                cut.FindAll(".settings-modal__body").Count));
    }

    [Fact]
    public async Task Click_SettingsButtonAfterReleaseNotes_OpensSettingsContent()
    {
        // Arrange.
        var cut = Render<SettingsButton>();
        await cut.InvokeAsync(() => cut.Instance.OpenReleaseNotes());
        cut.Find(".modal-shell__close-btn").Click();

        // Act.
        cut.Find("button.settings-btn").Click();

        // Assert.
        Assert.Equal(
            (1, 0),
            (cut.FindAll(".settings-modal__body").Count, cut.FindAll(".release-notes").Count));
    }

    private static void SetupCulture(string culture)
    {
        CultureInfo.CurrentUICulture = new CultureInfo(culture);
        CultureInfo.CurrentCulture = new CultureInfo(culture);
    }
}
