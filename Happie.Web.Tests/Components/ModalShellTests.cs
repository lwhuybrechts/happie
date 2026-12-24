using Bunit;
using Happie.Web.Components;
using Happie.Web.Resources;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Microsoft.JSInterop;
using Moq;

namespace Happie.Web.Tests.Components;

public class ModalShellTests : BunitContext
{
    private readonly Mock<IStringLocalizer<AppStrings>> _localizerMock = new();

    public ModalShellTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        SetupLocalizer();
        Services.AddSingleton(_localizerMock.Object);
    }

    [Fact]
    public void Render_IsOpenFalse_RendersNothingAndDoesNotLockScroll()
    {
        // Arrange.
        // Act.
        var cut = RenderShell(isOpen: false);

        // Assert.
        Assert.Empty(cut.FindAll(".modal-shell"));
        Assert.Empty(JSInterop.Invocations);
    }

    [Fact]
    public void Render_IsOpenTrue_ShowsTitleBodyAndLocksScroll()
    {
        // Arrange.
        // Act.
        var cut = RenderShell(isOpen: true);

        // Assert.
        Assert.Equal("Title", cut.Find(".modal-shell__title").TextContent.Trim());
        Assert.Equal("Body", cut.Find(".modal-shell__body").TextContent.Trim());
        Assert.Single(JSInterop.Invocations, x => x.Identifier == "happie.lockScroll");
    }

    [Fact]
    public void Render_IsOpenTrue_LinksDialogToTitle()
    {
        // Arrange.
        // Act.
        var cut = RenderShell(isOpen: true);

        // Assert.
        var titleId = cut.Find(".modal-shell__title").Id;
        Assert.Equal(titleId, cut.Find(".modal-shell").GetAttribute("aria-labelledby"));
        Assert.Equal("dialog", cut.Find(".modal-shell").GetAttribute("role"));
    }

    [Fact]
    public void Render_IsAlert_UsesAlertDialogRole()
    {
        // Arrange.
        // Act.
        var cut = RenderShell(isOpen: true, isAlert: true);

        // Assert.
        Assert.Equal("alertdialog", cut.Find(".modal-shell").GetAttribute("role"));
    }

    [Fact]
    public void Render_ShowCloseButtonFalse_HidesCloseButton()
    {
        // Arrange.
        // Act.
        var cut = RenderShell(isOpen: true, showCloseButton: false);

        // Assert.
        Assert.Empty(cut.FindAll(".modal-shell__close-btn"));
    }

    [Fact]
    public void Render_ErrorMessageSet_ShowsAlertBanner()
    {
        // Arrange.
        // Act.
        var cut = RenderShell(isOpen: true, errorMessage: "Something failed");

        // Assert.
        Assert.Equal("Something failed", cut.Find(".modal-shell__error[role=alert]").TextContent.Trim());
    }

    [Fact]
    public void Render_NoErrorMessageAndNoFooter_RendersNeitherBannerNorFooter()
    {
        // Arrange.
        // Act.
        var cut = RenderShell(isOpen: true);

        // Assert.
        Assert.Empty(cut.FindAll(".modal-shell__error"));
        Assert.Empty(cut.FindAll(".modal-shell__footer"));
    }

    [Fact]
    public void Render_FooterSet_RendersFooterContent()
    {
        // Arrange.
        // Act.
        var cut = RenderShell(isOpen: true, footer: builder => builder.AddMarkupContent(0, "<button class=\"footer-btn\">Go</button>"));

        // Assert.
        Assert.Single(cut.FindAll(".modal-shell__footer .footer-btn"));
    }

    [Fact]
    public void Render_FooterWithoutDivider_HasNoDividerClass()
    {
        // Arrange.
        // Act.
        var cut = RenderShell(isOpen: true, footer: builder => builder.AddMarkupContent(0, "Footer"));

        // Assert.
        Assert.Empty(cut.FindAll(".modal-shell__footer--divider"));
    }

    [Fact]
    public void Render_ShowFooterDivider_AddsDividerClass()
    {
        // Arrange.
        // Act.
        var cut = RenderShell(isOpen: true, footer: builder => builder.AddMarkupContent(0, "Footer"), showFooterDivider: true);

        // Assert.
        Assert.Single(cut.FindAll(".modal-shell__footer--divider"));
    }

    [Fact]
    public async Task CloseButtonClick_Always_InvokesOnClose()
    {
        // Arrange.
        var closeCount = 0;
        var cut = RenderShell(isOpen: true, onClose: () => closeCount++);

        // Act.
        await cut.Find(".modal-shell__close-btn").ClickAsync();

        // Assert.
        Assert.Equal(1, closeCount);
    }

    [Fact]
    public async Task OverlayClick_Always_InvokesOnClose()
    {
        // Arrange.
        var closeCount = 0;
        var cut = RenderShell(isOpen: true, onClose: () => closeCount++);

        // Act.
        await cut.Find(".modal-shell__overlay").ClickAsync();

        // Assert.
        Assert.Equal(1, closeCount);
    }

    [Fact]
    public void SetParameters_IsOpenChangesToFalse_UnlocksScroll()
    {
        // Arrange.
        var cut = RenderShell(isOpen: true);

        // Act.
        cut.Render(parameters => parameters.Add(x => x.IsOpen, false));

        // Assert.
        Assert.Single(JSInterop.Invocations, x => x.Identifier == "happie.unlockScroll");
        Assert.Empty(cut.FindAll(".modal-shell"));
    }

    [Fact]
    public void SetParameters_IsOpenStaysTrueAcrossRenders_LocksScrollOnlyOnce()
    {
        // Arrange.
        var cut = RenderShell(isOpen: true);

        // Act.
        cut.Render(parameters => parameters.Add(x => x.Title, "Other title"));

        // Assert.
        Assert.Single(JSInterop.Invocations, x => x.Identifier == "happie.lockScroll");
    }

    [Fact]
    public async Task DisposeAsync_WhileOpen_UnlocksScroll()
    {
        // Arrange.
        RenderShell(isOpen: true);

        // Act.
        await DisposeComponentsAsync();

        // Assert.
        Assert.Single(JSInterop.Invocations, x => x.Identifier == "happie.unlockScroll");
    }

    [Fact]
    public async Task DisposeAsync_WhileClosed_DoesNotUnlockScroll()
    {
        // Arrange.
        RenderShell(isOpen: false);

        // Act.
        await DisposeComponentsAsync();

        // Assert.
        Assert.DoesNotContain(JSInterop.Invocations, x => x.Identifier == "happie.unlockScroll");
    }

    private IRenderedComponent<ModalShell> RenderShell(
        bool isOpen,
        bool isAlert = false,
        bool showCloseButton = true,
        string? errorMessage = null,
        RenderFragment? footer = null,
        Action? onClose = null,
        bool showFooterDivider = false)
    {
        return Render<ModalShell>(parameters => parameters
            .Add(x => x.IsOpen, isOpen)
            .Add(x => x.ShowFooterDivider, showFooterDivider)
            .Add(x => x.Title, "Title")
            .Add(x => x.IsAlert, isAlert)
            .Add(x => x.ShowCloseButton, showCloseButton)
            .Add(x => x.ErrorMessage, errorMessage)
            .Add(x => x.ChildContent, builder => builder.AddMarkupContent(0, "Body"))
            .Add(x => x.Footer, footer)
            .Add(x => x.OnClose, EventCallback.Factory.Create(this, onClose ?? (() => { }))));
    }

    private void SetupLocalizer()
    {
        _localizerMock
            .Setup(x => x[It.IsAny<string>()])
            .Returns((string key) => new LocalizedString(key, key));
    }
}
