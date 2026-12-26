using Bunit;
using Bunit.TestDoubles;
using Happie.Web.Components;
using Happie.Web.Tests.Helpers;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace Happie.Web.Tests.Components;

public class SettingsModalTests : BunitContext
{
    public SettingsModalTests()
    {
        this.RegisterSettingsServices();
    }

    [Fact]
    public void Render_Closed_RendersNothing()
    {
        // Arrange & Act.
        var cut = RenderModal(isOpen: false);

        // Assert.
        Assert.Empty(cut.FindAll("[role='dialog']"));
    }

    [Fact]
    public void Render_Open_ContainsLocaleSwitcherAndThemeSwitcher()
    {
        // Arrange & Act.
        var cut = RenderModal(isOpen: true);

        // Assert.
        Assert.Equal(
            (1, 1),
            (cut.FindComponents<LocaleSwitcher>().Count, cut.FindComponents<ThemeSwitcher>().Count));
    }

    [Fact]
    public void Render_Open_ShowsOnlyLanguageAndAppearanceSectionTitles()
    {
        // Arrange & Act.
        var cut = RenderModal(isOpen: true);

        // Assert.
        Assert.Equal(
            ["Settings_Language", "Settings_Appearance"],
            cut.FindAll(".settings-modal__label").Select(x => x.TextContent.Trim()).ToList());
    }

    [Fact]
    public void Render_Open_ShowsAppVersion()
    {
        // Arrange & Act.
        var cut = RenderModal(isOpen: true);

        // Assert.
        Assert.Contains(SettingsServicesExtensions.AppVersion, cut.Find(".settings-modal__version").TextContent);
    }

    [Fact]
    public void Render_Open_ShowsLogoutButton()
    {
        // Arrange & Act.
        var cut = RenderModal(isOpen: true);

        // Assert.
        Assert.Equal("Logout", cut.Find(".modal-shell__footer button").TextContent.Trim());
    }

    [Fact]
    public void Click_Logout_EndsSessionAndNavigatesToLogin()
    {
        // Arrange.
        var cut = RenderModal(isOpen: true);

        // Act.
        cut.Find(".modal-shell__footer button").Click();

        // Assert.
        cut.WaitForAssertion(() => Assert.Contains(
            JSInterop.Invocations,
            x => x.Identifier == "localStorage.removeItem" && x.Arguments[0]?.ToString() == "jwt"));
        var navigationManager = (BunitNavigationManager)Services.GetRequiredService<NavigationManager>();
        Assert.EndsWith("/", navigationManager.History.Last().Uri);
    }

    [Fact]
    public void Click_CloseButton_InvokesOnClose()
    {
        // Arrange.
        var closeCount = 0;
        var cut = RenderModal(isOpen: true, onClose: () => closeCount++);

        // Act.
        cut.Find(".modal-shell__close-btn").Click();

        // Assert.
        Assert.Equal(1, closeCount);
    }

    private IRenderedComponent<SettingsModal> RenderModal(bool isOpen, Action? onClose = null)
    {
        return Render<SettingsModal>(parameters => parameters
            .Add(x => x.IsOpen, isOpen)
            .Add(x => x.OnClose, EventCallback.Factory.Create(this, onClose ?? (() => { }))));
    }
}
