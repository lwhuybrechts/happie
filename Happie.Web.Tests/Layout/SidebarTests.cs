using Bunit;
using Happie.Web.Components;
using Happie.Web.Layout;
using Happie.Web.Services;
using Happie.Web.Tests.Helpers;
using Microsoft.Extensions.DependencyInjection;

namespace Happie.Web.Tests.Layout;

public class SidebarTests : BunitContext
{
    public SidebarTests()
    {
        this.RegisterSettingsServices();
    }

    [Fact]
    public void Render_Always_ShowsSettingsButtonInsteadOfLocaleSwitcher()
    {
        // Arrange & Act.
        var cut = Render<Sidebar>();

        // Assert.
        Assert.Equal(
            (1, 0),
            (cut.FindComponents<SettingsButton>().Count, cut.FindComponents<LocaleSwitcher>().Count));
    }

    [Fact]
    public void Render_Always_DoesNotShowAppVersion()
    {
        // Arrange & Act.
        var cut = Render<Sidebar>();

        // Assert.
        Assert.DoesNotContain(SettingsServicesExtensions.AppVersion, cut.Markup);
    }

    [Fact]
    public void Click_SettingsButton_OpensSettingsModal()
    {
        // Arrange.
        var cut = Render<Sidebar>();

        // Act.
        cut.Find("button.settings-btn").Click();

        // Assert.
        Assert.Single(cut.FindAll("[role='dialog']"));
    }

    [Fact]
    public async Task Render_GuestSession_ShowsSettingsButton()
    {
        // Arrange.
        await SetupGuestSession();

        // Act.
        var cut = Render<Sidebar>();

        // Assert.
        Assert.Single(cut.FindAll("button.settings-btn"));
    }

    private async Task SetupGuestSession()
    {
        JSInterop.Setup<string?>("localStorage.getItem", ActiveHousemateService.RoleStorageKey)
            .SetResult(ActiveHousemateService.GuestRole);
        await Services.GetRequiredService<ActiveHousemateService>().InitializeAsync();
    }
}
