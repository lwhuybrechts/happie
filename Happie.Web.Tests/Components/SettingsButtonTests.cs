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
    public void Click_SettingsButton_OpensDialogServiceWithoutRenderingDialog()
    {
        // Arrange.
        var service = Services.GetRequiredService<SettingsDialogService>();
        var cut = Render<SettingsButton>();

        // Act.
        cut.Find("button.settings-btn").Click();

        // Assert.
        Assert.Equal((true, false, 0), (service.IsOpen, service.ShowReleaseNotesOnOpen, cut.FindAll("[role='dialog']").Count));
    }

    [Fact]
    public void Click_SettingsButtonWithHost_OpensDialogAndCloseKeepsPage()
    {
        // Arrange.
        var navigationManager = Services.GetRequiredService<NavigationManager>();
        navigationManager.NavigateTo("/calendar");
        var historyCount = ((BunitNavigationManager)navigationManager).History.Count;
        var host = Render<SettingsHost>();
        var cut = Render<SettingsButton>();
        cut.Find("button.settings-btn").Click();
        var openCount = host.FindAll("[role='dialog']").Count;

        // Act.
        host.Find(".modal-shell__close-btn").Click();

        // Assert.
        Assert.Equal(
            (1, 0, historyCount, "http://localhost/calendar"),
            (openCount, host.FindAll("[role='dialog']").Count, ((BunitNavigationManager)navigationManager).History.Count, navigationManager.Uri));
    }

    [Fact]
    public async Task Render_GuestSession_ShowsButtonAndOpensDialogService()
    {
        // Arrange.
        JSInterop.Setup<string?>("localStorage.getItem", ActiveHousemateService.RoleStorageKey)
            .SetResult(ActiveHousemateService.GuestRole);
        await Services.GetRequiredService<ActiveHousemateService>().InitializeAsync();
        var cut = Render<SettingsButton>();

        // Act.
        cut.Find("button.settings-btn").Click();

        // Assert.
        Assert.True(Services.GetRequiredService<SettingsDialogService>().IsOpen);
    }

    private static void SetupCulture(string culture)
    {
        CultureInfo.CurrentUICulture = new CultureInfo(culture);
        CultureInfo.CurrentCulture = new CultureInfo(culture);
    }
}
