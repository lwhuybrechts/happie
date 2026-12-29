using Bunit;
using ExpectedObjects;
using Happie.Web.Components;
using Happie.Web.Resources;
using Happie.Web.Tests.Helpers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;

namespace Happie.Web.Tests.Components;

public class PushDeviceViewTests : BunitContext
{
    private readonly PushSettingsTestServices _services;

    public PushDeviceViewTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        _services = PushSettingsTestServices.Register(this);
    }

    [Theory]
    [InlineData("unsupported", "PushSettings_StatusUnsupported")]
    [InlineData("denied", "PushSettings_StatusDenied")]
    public void Render_UnsupportedOrDenied_ShowsStatusAndHelpLinkWithoutActions(string permissionState, string statusKey)
    {
        // Arrange.
        _services.SetupPushStatus(permissionState);

        // Act.
        var cut = RenderView();

        // Assert.
        (Localize(statusKey), "/push-help", 0)
            .ToExpectedObject()
            .ShouldEqual((cut.Find(".push-settings__status-text").TextContent.Trim(),
                cut.Find("a.push-settings__link").GetAttribute("href"),
                cut.FindAll(".push-settings__action").Count));
    }

    [Fact]
    public void Render_NotEnabled_ShowsEnableButtonAndNoHelpLink()
    {
        // Arrange.
        _services.SetupPushStatus("default");

        // Act.
        var cut = RenderView();

        // Assert.
        (Localize("PushSettings_StatusNotEnabled"), Localize("PushSettings_EnableButton"), 0)
            .ToExpectedObject()
            .ShouldEqual((cut.Find(".push-settings__status-text").TextContent.Trim(),
                cut.Find(".push-settings__action").TextContent.Trim(),
                cut.FindAll("a.push-settings__link").Count));
    }

    [Fact]
    public void Render_Enabled_ShowsTurnOffButton()
    {
        // Arrange.
        _services.SetupPushStatus("granted", "https://push.example/endpoint");

        // Act.
        var cut = RenderView();

        // Assert.
        (Localize("PushSettings_StatusEnabled"), Localize("PushSettings_DisableButton"))
            .ToExpectedObject()
            .ShouldEqual((cut.Find(".push-settings__status-text").TextContent.Trim(),
                cut.Find(".push-settings__action").TextContent.Trim()));
    }

    [Fact]
    public void Render_DoesNotLoadOrShowNotificationTypes()
    {
        // Arrange.
        _services.SetupPushStatus("granted", "https://push.example/endpoint");

        // Act.
        var cut = RenderView();

        // Assert.
        Assert.Empty(cut.FindAll("button[role='switch']"));
    }

    [Fact]
    public void Render_Offline_ShowsOfflineNoticeAndDisablesAction()
    {
        // Arrange.
        _services.SetupPushStatus("granted", "https://push.example/endpoint");
        _services.SetupOffline();

        // Act.
        var cut = RenderView();

        // Assert.
        (Localize("PushSettings_OfflineNotice"), true)
            .ToExpectedObject()
            .ShouldEqual((cut.Find(".push-settings__notice").TextContent.Trim(),
                cut.Find(".push-settings__action").HasAttribute("disabled")));
    }

    [Fact]
    public void Click_EnableButton_EnableFails_ReportsErrorToHostInsteadOfShowingItInline()
    {
        // Arrange.
        _services.SetupPushStatus("default");
        var reportedErrors = new List<string?>();
        var cut = Render<PushDeviceView>(parameters => parameters
            .Add(x => x.OnErrorChanged, Microsoft.AspNetCore.Components.EventCallback.Factory.Create<string?>(
                this, message => reportedErrors.Add(message))));
        cut.WaitForState(() => cut.FindAll(".push-settings__action").Count > 0);

        // Act.
        cut.Find(".push-settings__action").Click();

        // Assert.
        cut.WaitForAssertion(() => (Localize("PushSettings_EnableError"), 0)
            .ToExpectedObject()
            .ShouldEqual((reportedErrors.Last(), cut.FindAll(".push-settings__error").Count)));
    }

    private IRenderedComponent<PushDeviceView> RenderView()
    {
        var cut = Render<PushDeviceView>();
        cut.WaitForState(() => cut.FindAll(".push-settings__status-text").Count > 0);
        return cut;
    }

    private string Localize(string key) =>
        Services.GetRequiredService<IStringLocalizer<AppStrings>>()[key].Value;
}
