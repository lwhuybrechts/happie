using System.Globalization;
using Bunit;
using Bunit.TestDoubles;
using Happie.Web.Components;
using Happie.Web.Resources;
using Happie.Web.Tests.Helpers;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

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
    public void Render_Open_ShowsLanguageAppearanceAndMoreSettingsSectionTitles()
    {
        // Arrange & Act.
        var cut = RenderModal(isOpen: true);

        // Assert.
        Assert.Equal(
            ["Settings_Language", "Settings_Appearance", "Settings_MoreSettings"],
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
        Assert.Equal("Logout", cut.Find(".modal-shell__footer .modal-btn--danger").TextContent.Trim());
    }

    [Fact]
    public void Render_Open_ShowsVersionInFooterAndNotInBody()
    {
        // Arrange & Act.
        var cut = RenderModal(isOpen: true);

        // Assert.
        Assert.Equal(
            (1, 0),
            (cut.FindAll(".modal-shell__footer .settings-modal__version").Count,
                cut.FindAll(".settings-modal__body .settings-modal__version").Count));
    }

    [Fact]
    public void Render_Open_ShowsVersionBeforeLogoutButtonInFooter()
    {
        // Arrange & Act.
        var cut = RenderModal(isOpen: true);

        // Assert.
        var footer = cut.Find(".settings-modal__footer");
        Assert.Equal(
            ("settings-modal__version", "modal-actions"),
            (footer.Children[0].ClassName, footer.Children[1].ClassName));
    }

    [Fact]
    public void Click_Logout_EndsSessionAndNavigatesToLogin()
    {
        // Arrange.
        var cut = RenderModal(isOpen: true);

        // Act.
        cut.Find(".modal-shell__footer .modal-btn--danger").Click();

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

    [Fact]
    public void Render_Open_ShowsVersionLinkAfterLabel()
    {
        // Arrange & Act.
        var cut = RenderModal(isOpen: true);

        // Assert.
        Assert.Equal(
            $"Settings_Version: v{SettingsServicesExtensions.AppVersion}",
            cut.Find(".settings-modal__version").TextContent.Trim());
        Assert.Single(cut.Find(".settings-modal__version").QuerySelectorAll("button.version-link"));
    }

    [Fact]
    public void Click_VersionLink_ShowsReleaseNotesWithBackButtonAndNoFooter()
    {
        // Arrange.
        SetupReleaseNotesService();
        var cut = RenderModal(isOpen: true);

        // Act.
        cut.Find(".version-link").Click();

        // Assert.
        Assert.Equal(
            ("ReleaseNotes_Title", 1, 0, 1),
            (cut.Find(".modal-shell__title").TextContent.Trim(),
                cut.FindAll("[aria-label='ReleaseNotes_Back']").Count,
                cut.FindAll(".modal-shell__footer").Count,
                cut.FindComponents<ReleaseNotesView>().Count));
    }

    [Fact]
    public void Click_BackButton_ReturnsToSettingsContent()
    {
        // Arrange.
        SetupReleaseNotesService();
        var cut = RenderModal(isOpen: true);
        cut.Find(".version-link").Click();

        // Act.
        cut.Find("[aria-label='ReleaseNotes_Back']").Click();

        // Assert.
        Assert.Equal("Settings_Title", cut.Find(".modal-shell__title").TextContent.Trim());
        Assert.Single(cut.FindAll(".modal-shell__footer"));
    }

    [Fact]
    public void Render_ShowReleaseNotesOnOpen_OpensOnReleaseNotesAndResetsOnReopen()
    {
        // Arrange.
        SetupReleaseNotesService();
        var cut = Render<SettingsModal>(parameters => parameters
            .Add(x => x.IsOpen, true)
            .Add(x => x.ShowReleaseNotesOnOpen, true));
        var titleWhenOpened = cut.Find(".modal-shell__title").TextContent.Trim();

        // Act.
        cut.Render(parameters => parameters.Add(x => x.IsOpen, false).Add(x => x.ShowReleaseNotesOnOpen, false));
        cut.Render(parameters => parameters.Add(x => x.IsOpen, true).Add(x => x.ShowReleaseNotesOnOpen, false));

        // Assert.
        Assert.Equal(
            ("ReleaseNotes_Title", "Settings_Title"),
            (titleWhenOpened, cut.Find(".modal-shell__title").TextContent.Trim()));
    }

    [Fact]
    public void Render_ClosedAndReopenedAfterViewingReleaseNotes_ShowsSettingsContent()
    {
        // Arrange.
        SetupReleaseNotesService();
        var cut = RenderModal(isOpen: true);
        cut.Find(".version-link").Click();

        // Act.
        cut.Render(parameters => parameters.Add(x => x.IsOpen, false));
        cut.Render(parameters => parameters.Add(x => x.IsOpen, true));

        // Assert.
        Assert.Equal(
            ("Settings_Title", 0),
            (cut.Find(".modal-shell__title").TextContent.Trim(), cut.FindAll(".release-notes").Count));
    }

    [Fact]
    public void Click_VersionLink_HidesLogoutButton()
    {
        // Arrange.
        SetupReleaseNotesService();
        var cut = RenderModal(isOpen: true);

        // Act.
        cut.Find(".version-link").Click();

        // Assert.
        Assert.Empty(cut.FindAll(".modal-btn--danger"));
    }

    [Fact]
    public void Click_VersionLink_KeepsOneDialogOnly()
    {
        // Arrange.
        SetupReleaseNotesService();
        var cut = RenderModal(isOpen: true);

        // Act.
        cut.Find(".version-link").Click();

        // Assert.
        Assert.Single(cut.FindAll("[role='dialog']"));
    }

    [Fact]
    public void Render_Open_VersionLinkAndBackButtonHaveAccessibleNames()
    {
        // Arrange.
        SetupReleaseNotesService();
        var cut = RenderModal(isOpen: true);
        var versionLinkName = cut.Find(".version-link").GetAttribute("aria-label");

        // Act.
        cut.Find(".version-link").Click();

        // Assert.
        Assert.Equal(
            ("VersionLink_AriaLabel", "ReleaseNotes_Back"),
            (versionLinkName, cut.Find(".settings-modal__back-btn").GetAttribute("aria-label")));
    }

    [Fact]
    public void Render_Open_VersionLinkLooksLikeLinkAndNotLikeButton()
    {
        // Arrange & Act.
        var cut = RenderModal(isOpen: true);

        // Assert.
        var versionLink = cut.Find(".settings-modal__version button");
        Assert.Equal(
            ("version-link", 0),
            (versionLink.GetAttribute("class"), cut.FindAll(".settings-modal__version [class*='btn']").Count));
    }

    [Fact]
    public void Render_WhatsNewSinceVersion_OpensOnWhatsNewViewWithoutBackArrowAndLogout()
    {
        // Arrange.
        SetupReleaseNotesService();

        // Act.
        var cut = RenderWhatsNewModal("1.0.5");

        // Assert.
        Assert.Equal(
            ("WhatsNew_Title", 0, 0, 0, 1),
            (cut.Find(".modal-shell__title").TextContent.Trim(),
                cut.FindAll("[aria-label='ReleaseNotes_Back']").Count,
                cut.FindAll(".modal-btn--danger").Count,
                cut.FindAll(".settings-modal__body").Count,
                cut.FindAll("[role='dialog']").Count));
    }

    [Theory]
    [InlineData("nl", "Wat is er nieuw")]
    [InlineData("en", "What's new")]
    public void Render_WhatsNewSinceVersion_ShowsTitleInActiveLanguage(string culture, string expectedTitle)
    {
        // Arrange.
        SetupReleaseNotesService();
        SetupRealLocalizer(culture);

        // Act.
        var cut = RenderWhatsNewModal("1.0.5");

        // Assert.
        Assert.Equal(expectedTitle, cut.Find(".modal-shell__title").TextContent.Trim());
    }

    [Fact]
    public void Render_WhatsNewSinceVersion_ShowsBothHintsAboveCloseButton()
    {
        // Arrange.
        SetupReleaseNotesService();

        // Act.
        var cut = RenderWhatsNewModal("1.0.5");

        // Assert.
        var footer = cut.Find(".modal-shell__footer");
        Assert.Equal(
            ("whats-new__hint", "WhatsNew_HintDesktop", "WhatsNew_HintMobile", "modal-actions", "WhatsNew_Close"),
            (footer.Children[0].ClassName,
                footer.Children[0].QuerySelector(".whats-new__hint-text--desktop")!.TextContent.Trim(),
                footer.Children[0].QuerySelector(".whats-new__hint-text--mobile")!.TextContent.Trim(),
                footer.Children[1].ClassName,
                footer.Children[1].QuerySelector("button")!.TextContent.Trim()));
    }

    [Fact]
    public void Click_WhatsNewCloseButton_InvokesOnClose()
    {
        // Arrange.
        SetupReleaseNotesService();
        var closeCount = 0;
        var cut = RenderWhatsNewModal("1.0.5", onClose: () => closeCount++);

        // Act.
        cut.Find(".modal-shell__footer .modal-actions button").Click();

        // Assert.
        Assert.Equal(1, closeCount);
    }

    [Fact]
    public void Render_WhatsNewSinceVersion_PassesVersionToReleaseNotesView()
    {
        // Arrange.
        SetupReleaseNotesService();

        // Act.
        var cut = RenderWhatsNewModal("1.0.5");

        // Assert.
        Assert.Equal("1.0.5", cut.FindComponent<ReleaseNotesView>().Instance.NewSinceVersion);
    }

    [Fact]
    public void Render_WhatsNewSinceVersionAndShowReleaseNotesOnOpen_OpensOnWhatsNewView()
    {
        // Arrange.
        SetupReleaseNotesService();

        // Act.
        var cut = Render<SettingsModal>(parameters => parameters
            .Add(x => x.IsOpen, true)
            .Add(x => x.ShowReleaseNotesOnOpen, true)
            .Add(x => x.WhatsNewSinceVersion, "1.0.5"));

        // Assert.
        Assert.Equal("WhatsNew_Title", cut.Find(".modal-shell__title").TextContent.Trim());
    }

    [Fact]
    public void Render_WithoutWhatsNewSinceVersion_ReleaseNotesViewHasNoVersion()
    {
        // Arrange.
        SetupReleaseNotesService();
        var cut = RenderModal(isOpen: true);

        // Act.
        cut.Find(".version-link").Click();

        // Assert.
        Assert.Null(cut.FindComponent<ReleaseNotesView>().Instance.NewSinceVersion);
    }

    private IRenderedComponent<SettingsModal> RenderModal(bool isOpen, Action? onClose = null)
    {
        return Render<SettingsModal>(parameters => parameters
            .Add(x => x.IsOpen, isOpen)
            .Add(x => x.OnClose, EventCallback.Factory.Create(this, onClose ?? (() => { }))));
    }

    private IRenderedComponent<SettingsModal> RenderWhatsNewModal(string sinceVersion, Action? onClose = null)
    {
        return Render<SettingsModal>(parameters => parameters
            .Add(x => x.IsOpen, true)
            .Add(x => x.WhatsNewSinceVersion, sinceVersion)
            .Add(x => x.OnClose, EventCallback.Factory.Create(this, onClose ?? (() => { }))));
    }

    private void SetupRealLocalizer(string culture)
    {
        CultureInfo.CurrentUICulture = new CultureInfo(culture);
        CultureInfo.CurrentCulture = new CultureInfo(culture);
        var factory = new ResourceManagerStringLocalizerFactory(
            Options.Create(new LocalizationOptions()),
            NullLoggerFactory.Instance);
        Services.AddSingleton<IStringLocalizer<AppStrings>>(new StringLocalizer<AppStrings>(factory));
    }

    private void SetupReleaseNotesService()
    {
        this.RegisterReleaseNotesService();
    }
}
