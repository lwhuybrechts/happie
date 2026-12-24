using Bunit;
using Happie.Web.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;

namespace Happie.Web.Tests.Components;

public class ConfirmModalTests : BunitContext
{
    public ConfirmModalTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddLocalization();
    }

    [Fact]
    public void Render_Always_ShowsTitleMessageAndButtonLabels()
    {
        // Arrange.
        // Act.
        var cut = RenderModal();

        // Assert.
        Assert.Equal("Title", cut.Find(".modal-shell__title").TextContent.Trim());
        Assert.Equal("Message", cut.Find(".confirm-modal__message").TextContent.Trim());
        Assert.Equal("Cancel", cut.Find(".modal-btn--cancel").TextContent.Trim());
        Assert.Equal("Confirm", cut.Find(".modal-btn--danger").TextContent.Trim());
    }

    [Fact]
    public void Render_Always_LocksBackgroundScroll()
    {
        // Arrange.
        // Act.
        RenderModal();

        // Assert.
        Assert.Single(JSInterop.Invocations, x => x.Identifier == "happie.lockScroll");
    }

    [Fact]
    public async Task DisposeAsync_AfterRender_UnlocksBackgroundScroll()
    {
        // Arrange.
        var cut = RenderModal();

        // Act.
        await DisposeComponentsAsync();

        // Assert.
        Assert.Single(JSInterop.Invocations, x => x.Identifier == "happie.unlockScroll");
    }

    [Fact]
    public async Task ConfirmClick_Always_InvokesOnConfirmOnly()
    {
        // Arrange.
        var confirmCount = 0;
        var cancelCount = 0;
        var cut = RenderModal(() => confirmCount++, () => cancelCount++);

        // Act.
        await cut.Find(".modal-btn--danger").ClickAsync();

        // Assert.
        Assert.Equal(1, confirmCount);
        Assert.Equal(0, cancelCount);
    }

    [Fact]
    public async Task CancelClick_Always_InvokesOnCancelOnly()
    {
        // Arrange.
        var confirmCount = 0;
        var cancelCount = 0;
        var cut = RenderModal(() => confirmCount++, () => cancelCount++);

        // Act.
        await cut.Find(".modal-btn--cancel").ClickAsync();

        // Assert.
        Assert.Equal(0, confirmCount);
        Assert.Equal(1, cancelCount);
    }

    [Fact]
    public async Task OverlayClick_Always_InvokesOnCancel()
    {
        // Arrange.
        var cancelCount = 0;
        var cut = RenderModal(onCancel: () => cancelCount++);

        // Act.
        await cut.Find(".modal-shell__overlay").ClickAsync();

        // Assert.
        Assert.Equal(1, cancelCount);
    }

    private IRenderedComponent<ConfirmModal> RenderModal(Action? onConfirm = null, Action? onCancel = null)
    {
        return Render<ConfirmModal>(parameters => parameters
            .Add(x => x.Title, "Title")
            .Add(x => x.Message, "Message")
            .Add(x => x.CancelText, "Cancel")
            .Add(x => x.ConfirmText, "Confirm")
            .Add(x => x.OnConfirm, EventCallback.Factory.Create(this, onConfirm ?? (() => { })))
            .Add(x => x.OnCancel, EventCallback.Factory.Create(this, onCancel ?? (() => { }))));
    }
}
