using AngleSharp.Dom;
using Bunit;
using ExpectedObjects;
using Happie.Shared.Contracts;
using Happie.Shared.Domain;
using Happie.Web.Components;
using Happie.Web.Resources;
using Happie.Web.Tests.Helpers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;

namespace Happie.Web.Tests.Components;

public class PushTypesViewTests : BunitContext
{
    private const string SwitchSelector = "button[role='switch']";

    private readonly PushSettingsTestServices _services;

    public PushTypesViewTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        _services = PushSettingsTestServices.Register(this);
    }

    [Fact]
    public void Render_Enabled_ShowsAllTypesWithEnabledTogglesAndNoHint()
    {
        // Arrange.
        SetupEnabledDevice(PushSettingsTestServices.CreatePreferences());

        // Act.
        var cut = RenderView();

        // Assert.
        (Enum.GetValues<NotificationType>().Length, 0, 0)
            .ToExpectedObject()
            .ShouldEqual((cut.FindAll(SwitchSelector).Count,
                cut.FindAll(SwitchSelector).Count(x => x.HasAttribute("disabled")),
                cut.FindAll(".push-settings__hint").Count));
    }

    [Fact]
    public void Render_Enabled_ShowsNoHeadingAboveTheTypes()
    {
        // Arrange.
        SetupEnabledDevice(PushSettingsTestServices.CreatePreferences());

        // Act.
        var cut = RenderView();

        // Assert.
        Assert.Empty(cut.FindAll(".push-settings__types > h3"));
    }

    [Fact]
    public void Render_NotEnabled_DisablesTogglesAndScopeSelectsAndShowsDeviceHint()
    {
        // Arrange.
        _services.SetupPushStatus("default");
        _services.SetupLoadPreferences(PushSettingsTestServices.CreatePreferences());

        // Act.
        var cut = RenderView();

        // Assert.
        (Enum.GetValues<NotificationType>().Length, 6, Localize("PushTypes_DeviceHint"))
            .ToExpectedObject()
            .ShouldEqual((cut.FindAll(SwitchSelector).Count(x => x.HasAttribute("disabled")),
                cut.FindAll("select").Count(x => x.HasAttribute("disabled")),
                cut.Find(".push-settings__hint").TextContent.Trim()));
    }

    [Fact]
    public async Task Render_OfflineWithLoadedPreferences_DisablesControlsAndShowsOfflineNotice()
    {
        // Arrange.
        SetupEnabledDevice(PushSettingsTestServices.CreatePreferences());
        await _services.Preferences.LoadAsync();
        _services.SetupOffline();

        // Act.
        var cut = RenderView();

        // Assert.
        (Localize("PushSettings_OfflineNotice"), Enum.GetValues<NotificationType>().Length)
            .ToExpectedObject()
            .ShouldEqual((cut.Find(".push-settings__notice").TextContent.Trim(),
                cut.FindAll(SwitchSelector).Count(x => x.HasAttribute("disabled"))));
    }

    [Fact]
    public void Render_OfflineWithoutLoadedPreferences_ShowsNotLoadedNoticeAndNoTypes()
    {
        // Arrange.
        SetupEnabledDevice(PushSettingsTestServices.CreatePreferences());
        _services.SetupOffline();

        // Act.
        var cut = RenderView();

        // Assert.
        (Localize("PushSettings_OfflineNotLoaded"), 0)
            .ToExpectedObject()
            .ShouldEqual((cut.Find(".push-settings__notice").TextContent.Trim(), cut.FindAll(SwitchSelector).Count));
    }

    [Fact]
    public void Render_LoadFails_ShowsLoadErrorAndNoTypes()
    {
        // Arrange.
        _services.SetupPushStatus("granted", "https://push.example/endpoint");
        _services.SetupLoadFailure();

        // Act.
        var cut = RenderView();

        // Assert.
        (Localize("PushSettings_LoadError"), 0)
            .ToExpectedObject()
            .ShouldEqual((cut.Find(".push-settings__error").TextContent.Trim(), cut.FindAll(SwitchSelector).Count));
    }

    [Fact]
    public void Click_Toggle_SaveSucceeds_ShowsSavedValueAndNoError()
    {
        // Arrange.
        SetupEnabledDevice(PushSettingsTestServices.CreatePreferences());
        _services.SetupSavePreferences(PushSettingsTestServices.CreatePreferences(NotificationType.Dish));
        var cut = RenderView();

        // Act.
        FindSwitch(cut, NotificationType.Dish).Click();

        // Assert.
        cut.WaitForAssertion(() => ("false", 0)
            .ToExpectedObject()
            .ShouldEqual((FindSwitch(cut, NotificationType.Dish).GetAttribute("aria-checked"), cut.FindAll(".push-settings__error").Count)));
    }

    [Fact]
    public void Click_Toggle_SaveFails_RevertsToggleAndShowsError()
    {
        // Arrange.
        SetupEnabledDevice(PushSettingsTestServices.CreatePreferences());
        _services.SetupSaveFailure();
        var cut = RenderView();

        // Act.
        FindSwitch(cut, NotificationType.Dish).Click();

        // Assert.
        cut.WaitForAssertion(() => (Localize("PushSettings_SaveError"), "true")
            .ToExpectedObject()
            .ShouldEqual((cut.Find(".push-settings__error").TextContent.Trim(),
                FindSwitch(cut, NotificationType.Dish).GetAttribute("aria-checked"))));
    }

    [Fact]
    public void Click_Toggle_SaveFailsWithErrorCallback_ReportsErrorToHostInsteadOfShowingItInline()
    {
        // Arrange.
        SetupEnabledDevice(PushSettingsTestServices.CreatePreferences());
        _services.SetupSaveFailure();
        var reportedErrors = new List<string?>();
        var cut = Render<PushTypesView>(parameters => parameters
            .Add(x => x.OnErrorChanged, Microsoft.AspNetCore.Components.EventCallback.Factory.Create<string?>(
                this, message => reportedErrors.Add(message))));
        cut.WaitForState(() => cut.FindAll(SwitchSelector).Count > 0);

        // Act.
        FindSwitch(cut, NotificationType.Dish).Click();

        // Assert.
        cut.WaitForAssertion(() => (Localize("PushSettings_SaveError"), 0)
            .ToExpectedObject()
            .ShouldEqual((reportedErrors.Last(), cut.FindAll(".push-settings__error").Count)));
    }

    [Fact]
    public void Render_AutomaticAndNudgeTypes_ShowsScopeSelectOnlyForAutomaticTypes()
    {
        // Arrange.
        SetupEnabledDevice(PushSettingsTestServices.CreatePreferences());

        // Act.
        var cut = RenderView();

        // Assert.
        var rows = cut.FindAll(".notification-type-row");
        new List<bool> { false, false, true, true, true, true, true, true }
            .ToExpectedObject()
            .ShouldEqual(rows.Select(x => x.QuerySelector("select") is not null).ToList());
    }

    [Fact]
    public void Render_AutomaticTypeTurnedOff_DisablesOnlyItsScopeSelect()
    {
        // Arrange.
        SetupEnabledDevice(PushSettingsTestServices.CreatePreferences(NotificationType.Attendance));

        // Act.
        var cut = RenderView();

        // Assert.
        new List<bool> { true, false, false, false, false, false }
            .ToExpectedObject()
            .ShouldEqual(cut.FindAll("select").Select(x => x.HasAttribute("disabled")).ToList());
    }

    [Fact]
    public void Change_ScopeSelect_SavesNewScope()
    {
        // Arrange.
        SetupEnabledDevice(PushSettingsTestServices.CreatePreferences());
        _services.SetupSavePreferences(PushSettingsTestServices.CreatePreferences());
        var cut = RenderView();

        // Act.
        cut.FindAll("select")[0].Change(nameof(DateScope.TodayAndFuture));

        // Assert.
        cut.WaitForState(() => _services.SavedRequestBodies.Count > 0);
        Assert.Contains("\"dateScope\":1", _services.SavedRequestBodies.Single());
    }

    private void SetupEnabledDevice(NotificationPreferencesResponse preferences)
    {
        _services.SetupPushStatus("granted", "https://push.example/endpoint");
        _services.SetupLoadPreferences(preferences);
    }

    private IRenderedComponent<PushTypesView> RenderView()
    {
        var cut = Render<PushTypesView>();
        cut.WaitForState(() => cut.FindAll(".loading-dots").Count == 0
            && (cut.FindAll(SwitchSelector).Count > 0 || cut.FindAll(".push-settings__notice, .push-settings__error").Count > 0));
        return cut;
    }

    private static IElement FindSwitch(IRenderedComponent<PushTypesView> cut, NotificationType type) =>
        cut.FindAll(SwitchSelector)[(int)type];

    private string Localize(string key) =>
        Services.GetRequiredService<IStringLocalizer<AppStrings>>()[key].Value;
}
