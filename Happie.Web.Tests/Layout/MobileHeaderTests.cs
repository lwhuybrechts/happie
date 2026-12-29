using Bunit;
using Happie.Web.Components;
using Happie.Web.Layout;
using Happie.Web.Services;
using Happie.Web.Tests.Helpers;
using Microsoft.Extensions.DependencyInjection;

namespace Happie.Web.Tests.Layout;

public class MobileHeaderTests : BunitContext
{
    public MobileHeaderTests()
    {
        this.RegisterSettingsServices();
    }

    [Fact]
    public void Render_Always_ShowsSettingsButtonInsteadOfLocaleSwitcher()
    {
        // Arrange & Act.
        var cut = Render<MobileHeader>();

        // Assert.
        Assert.Equal(
            (1, 0),
            (cut.FindComponents<SettingsButton>().Count, cut.FindComponents<LocaleSwitcher>().Count));
    }

    [Fact]
    public void Click_SettingsButton_OpensDialogServiceWithoutRenderingDialog()
    {
        // Arrange.
        var service = Services.GetRequiredService<SettingsDialogService>();
        var cut = Render<MobileHeader>();

        // Act.
        cut.Find("button.settings-btn").Click();

        // Assert.
        Assert.Equal((true, 0), (service.IsOpen, cut.FindAll("[role='dialog']").Count));
    }

    [Fact]
    public async Task Render_GuestSession_ShowsSettingsButton()
    {
        // Arrange.
        await SetupGuestSession();

        // Act.
        var cut = Render<MobileHeader>();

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
