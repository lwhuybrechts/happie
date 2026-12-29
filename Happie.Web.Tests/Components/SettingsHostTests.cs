using Bunit;
using Happie.Web.Components;
using Happie.Web.Layout;
using Happie.Web.Services;
using Happie.Web.Tests.Helpers;
using Microsoft.Extensions.DependencyInjection;

namespace Happie.Web.Tests.Components;

public class SettingsHostTests : BunitContext
{
    public SettingsHostTests()
    {
        this.RegisterSettingsServices();
        this.RegisterReleaseNotesService();
    }

    [Fact]
    public void Render_Initially_RendersOneClosedSettingsModal()
    {
        // Arrange & Act.
        var cut = Render<SettingsHost>();

        // Assert.
        Assert.Equal(
            (1, 0),
            (cut.FindComponents<SettingsModal>().Count, cut.FindAll("[role='dialog']").Count));
    }

    [Fact]
    public void Open_ServiceOpened_RendersOneDialog()
    {
        // Arrange.
        var service = Services.GetRequiredService<SettingsDialogService>();
        var cut = Render<SettingsHost>();

        // Act.
        service.Open();

        // Assert.
        Assert.Equal(
            (1, 1, 0),
            (cut.FindComponents<SettingsModal>().Count, cut.FindAll("[role='dialog']").Count, cut.FindComponents<ReleaseNotesView>().Count));
    }

    [Fact]
    public void Close_ServiceClosed_RemovesDialog()
    {
        // Arrange.
        var service = Services.GetRequiredService<SettingsDialogService>();
        var cut = Render<SettingsHost>();
        service.Open();

        // Act.
        service.Close();

        // Assert.
        Assert.Empty(cut.FindAll("[role='dialog']"));
    }

    [Fact]
    public void OpenReleaseNotes_ServiceOpenedOnReleaseNotes_ShowsReleaseNotesView()
    {
        // Arrange.
        var service = Services.GetRequiredService<SettingsDialogService>();
        var cut = Render<SettingsHost>();

        // Act.
        service.OpenReleaseNotes();

        // Assert.
        Assert.Equal(
            (1, 1),
            (cut.FindAll("[role='dialog']").Count, cut.FindComponents<ReleaseNotesView>().Count));
    }

    [Fact]
    public void Click_SidebarVersionLink_HostShowsReleaseNotesViewAndSidebarHoldsNoDialog()
    {
        // Arrange.
        var host = Render<SettingsHost>();
        var sidebar = Render<Sidebar>();

        // Act.
        sidebar.Find("button.version-link").Click();

        // Assert.
        Assert.Equal(
            (1, 1, 0),
            (host.FindAll("[role='dialog']").Count, host.FindComponents<ReleaseNotesView>().Count, sidebar.FindAll("[role='dialog']").Count));
    }

    [Fact]
    public void Open_DialogOpen_LayoutComponentsHoldNoDialog()
    {
        // Arrange.
        var host = Render<SettingsHost>();
        var sidebar = Render<Sidebar>();
        var mobileHeader = Render<MobileHeader>();
        var mobileBottomNav = Render<MobileBottomNav>();

        // Act.
        mobileHeader.Find("button.settings-btn").Click();

        // Assert.
        Assert.Equal(
            (1, 0, 0, 0),
            (host.FindAll("[role='dialog']").Count,
                sidebar.FindAll("[role='dialog']").Count,
                mobileHeader.FindAll("[role='dialog']").Count,
                mobileBottomNav.FindAll("[role='dialog']").Count));
    }
}
