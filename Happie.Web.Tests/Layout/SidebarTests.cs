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
        this.RegisterReleaseNotesService();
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
    public void Render_Always_ShowsAppVersionAsLink()
    {
        // Arrange & Act.
        var cut = Render<Sidebar>();

        // Assert.
        Assert.Contains(SettingsServicesExtensions.AppVersion, cut.Find("button.version-link").TextContent);
    }

    [Fact]
    public void Render_Always_BottomRowHoldsAvatarVersionLinkAndSettingsButtonInOrder()
    {
        // Arrange & Act.
        var cut = Render<Sidebar>();

        // Assert.
        var children = cut.Find(".sidebar__bottom-row").Children;
        Assert.Equal(
            ("sidebar__bottom-start version-link sidebar__bottom-end", 1, 1),
            (string.Join(" ", children.Select(x => x.GetAttribute("class"))),
                children[0].QuerySelectorAll(".avatar").Length,
                children[2].QuerySelectorAll("button.settings-btn").Length));
    }

    [Fact]
    public void Click_VersionLink_OpensSettingsModalOnReleaseNotesView()
    {
        // Arrange.
        var cut = Render<Sidebar>();

        // Act.
        cut.Find("button.version-link").Click();

        // Assert.
        Assert.Equal(
            (1, 1, 0),
            (cut.FindAll("[role='dialog']").Count,
                cut.FindAll(".release-notes").Count,
                cut.FindAll(".settings-modal__body").Count));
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
