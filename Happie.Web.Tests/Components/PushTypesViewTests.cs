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

    private const string RadioSelector = "input[type='radio']";

    private const string WarningSelector = ".push-settings__warning";

    private const string DeviceLinkSelector = ".push-settings__device-link";

    private static readonly NotificationType[] DisplayOrder =
    [
        NotificationType.NudgeStandard,
        NotificationType.NudgeCustom,
        NotificationType.Attendance,
        NotificationType.Chef,
        NotificationType.Dish,
        NotificationType.DinnerTime,
        NotificationType.Comment,
        NotificationType.Guests,
    ];

    private readonly PushSettingsTestServices _services;

    public PushTypesViewTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        _services = PushSettingsTestServices.Register(this);
    }

    [Fact]
    public void Render_Enabled_ShowsSwitchForEveryType()
    {
        // Arrange.
        SetupEnabledDevice(PushSettingsTestServices.CreatePreferences());

        // Act.
        var cut = RenderView();

        // Assert.
        Enum.GetValues<NotificationType>().Length
            .ToExpectedObject()
            .ShouldEqual(cut.FindAll(SwitchSelector).Count);
    }

    [Fact]
    public void Render_Enabled_ShowsChefDirectlyBelowAttendance()
    {
        // Arrange.
        SetupEnabledDevice(PushSettingsTestServices.CreatePreferences());

        // Act.
        var cut = RenderView();

        // Assert.
        DisplayOrder
            .Select(x => Localize($"PushSettings_Type_{x}_Name"))
            .ToList()
            .ToExpectedObject()
            .ShouldEqual(cut.FindAll(".notification-type-row__name").Select(x => x.TextContent).ToList());
    }

    [Fact]
    public void Render_Enabled_ShowsNoWarning()
    {
        // Arrange.
        SetupEnabledDevice(PushSettingsTestServices.CreatePreferences());

        // Act.
        var cut = RenderView();

        // Assert.
        Assert.Empty(cut.FindAll(WarningSelector));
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
    public void Render_NotEnabled_ShowsDeviceWarning()
    {
        // Arrange.
        SetupNotEnabledDevice(PushSettingsTestServices.CreatePreferences());

        // Act.
        var cut = RenderView();

        // Assert.
        (Localize("PushTypes_DeviceHintBefore") + Localize("PushTypes_DeviceHintLink") + Localize("PushTypes_DeviceHintAfter"))
            .ToExpectedObject()
            .ShouldEqual(cut.Find(WarningSelector).TextContent.Trim());
    }

    [Fact]
    public void Render_NotEnabled_ShowsDeviceLinkAsButton()
    {
        // Arrange.
        SetupNotEnabledDevice(PushSettingsTestServices.CreatePreferences());

        // Act.
        var cut = RenderView();

        // Assert.
        (Localize("PushTypes_DeviceHintLink"), "button")
            .ToExpectedObject()
            .ShouldEqual((cut.Find(DeviceLinkSelector).TextContent.Trim(), cut.Find(DeviceLinkSelector).GetAttribute("type")));
    }

    [Fact]
    public void Click_DeviceLink_RaisesOnOpenDevice()
    {
        // Arrange.
        SetupNotEnabledDevice(PushSettingsTestServices.CreatePreferences());
        var openCount = 0;
        var cut = RenderView(parameters => parameters
            .Add(x => x.OnOpenDevice, Microsoft.AspNetCore.Components.EventCallback.Factory.Create(this, () => openCount++)));
        cut.WaitForState(() => cut.FindAll(DeviceLinkSelector).Count > 0);

        // Act.
        cut.Find(DeviceLinkSelector).Click();

        // Assert.
        Assert.Equal(1, openCount);
    }

    [Fact]
    public void Render_NotEnabled_KeepsSwitchesEnabled()
    {
        // Arrange.
        SetupNotEnabledDevice(PushSettingsTestServices.CreatePreferences());

        // Act.
        var cut = RenderView();

        // Assert.
        Assert.All(cut.FindAll(SwitchSelector), x => Assert.False(x.HasAttribute("disabled")));
    }

    [Fact]
    public void Render_NotEnabled_KeepsScopeControlsEnabled()
    {
        // Arrange.
        SetupNotEnabledDevice(PushSettingsTestServices.CreatePreferences());

        // Act.
        var cut = RenderView();

        // Assert.
        Assert.All(cut.FindAll(RadioSelector), x => Assert.False(x.HasAttribute("disabled")));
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
    public async Task Render_OfflineWithLoadedPreferences_DisablesScopeControls()
    {
        // Arrange.
        SetupEnabledDevice(PushSettingsTestServices.CreatePreferences());
        await _services.Preferences.LoadAsync();
        _services.SetupOffline();

        // Act.
        var cut = RenderView();

        // Assert.
        Assert.All(cut.FindAll(RadioSelector), x => Assert.True(x.HasAttribute("disabled")));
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
    public void Click_Toggle_NotEnabledDevice_SavesChange()
    {
        // Arrange.
        SetupNotEnabledDevice(PushSettingsTestServices.CreatePreferences());
        _services.SetupSavePreferences(PushSettingsTestServices.CreatePreferences(NotificationType.Dish));
        var cut = RenderView();

        // Act.
        FindSwitch(cut, NotificationType.Dish).Click();

        // Assert.
        cut.WaitForAssertion(() => Assert.Single(_services.SavedRequestBodies));
    }

    [Fact]
    public void Render_AutomaticAndNudgeTypes_ShowsScopeControlOnlyForAutomaticTypes()
    {
        // Arrange.
        SetupEnabledDevice(PushSettingsTestServices.CreatePreferences());

        // Act.
        var cut = RenderView();

        // Assert.
        new List<bool> { false, false, true, true, true, true, true, true }
            .ToExpectedObject()
            .ShouldEqual(cut.FindAll(".notification-type-row").Select(x => x.QuerySelector("[role='radiogroup']") is not null).ToList());
    }

    [Fact]
    public void Render_AutomaticTypeTurnedOff_CollapsesItsScopeControlAndMakesItInert()
    {
        // Arrange.
        SetupEnabledDevice(PushSettingsTestServices.CreatePreferences(NotificationType.Attendance));

        // Act.
        var cut = RenderView();

        // Assert.
        var scopes = cut.FindAll(".notification-type-row__scope");
        new List<bool> { false, true, true, true, true, true }
            .ToExpectedObject()
            .ShouldEqual(scopes.Select(x => x.ClassList.Contains("notification-type-row__scope--open")).ToList());
        new List<bool> { true, false, false, false, false, false }
            .ToExpectedObject()
            .ShouldEqual(scopes.Select(x => x.HasAttribute("inert")).ToList());
    }

    [Fact]
    public void Click_ScopeRadio_SavesNewScope()
    {
        // Arrange.
        SetupEnabledDevice(PushSettingsTestServices.CreatePreferences());
        _services.SetupSavePreferences(PushSettingsTestServices.CreatePreferences());
        var cut = RenderView();

        // Act.
        cut.FindAll(RadioSelector)[1].Change(true);

        // Assert.
        cut.WaitForState(() => _services.SavedRequestBodies.Count > 0);
        Assert.Contains("\"dateScope\":1", _services.SavedRequestBodies.Single());
    }

    [Fact]
    public void Render_AutomaticType_NamesScopeGroupWithTypeNameAndNoVisibleLabel()
    {
        // Arrange.
        SetupEnabledDevice(PushSettingsTestServices.CreatePreferences());

        // Act.
        var cut = RenderView();

        // Assert.
        (string.Format(Localize("PushSettings_ScopeAriaLabel"), Localize("PushSettings_Type_Attendance_Name")), 0)
            .ToExpectedObject()
            .ShouldEqual((cut.FindAll("[role='radiogroup']")[0].GetAttribute("aria-label"), cut.FindAll(".notification-type-row__scope-label").Count));
    }

    [Fact]
    public void Render_AutomaticType_ShowsFutureScopeOptionText()
    {
        // Arrange.
        SetupEnabledDevice(PushSettingsTestServices.CreatePreferences());

        // Act.
        var cut = RenderView();

        // Assert.
        Assert.Equal(Localize("PushSettings_Scope_TodayAndFuture"), cut.FindAll(".notification-type-row__segment")[1].TextContent.Trim());
    }

    private void SetupEnabledDevice(NotificationPreferencesResponse preferences)
    {
        _services.SetupPushStatus("granted", "https://push.example/endpoint");
        _services.SetupLoadPreferences(preferences);
    }

    private void SetupNotEnabledDevice(NotificationPreferencesResponse preferences)
    {
        _services.SetupPushStatus("default");
        _services.SetupLoadPreferences(preferences);
    }

    private IRenderedComponent<PushTypesView> RenderView(Action<ComponentParameterCollectionBuilder<PushTypesView>>? parameters = null)
    {
        var cut = parameters is null ? Render<PushTypesView>() : Render<PushTypesView>(parameters);

        // Wait until the preferences are loaded, because the view renders again after the device status arrives.
        cut.WaitForState(() => cut.FindAll(".loading-dots").Count == 0
            && (cut.FindAll(SwitchSelector).Count > 0 || cut.FindAll(".push-settings__notice, .push-settings__error").Count > 0));
        return cut;
    }

    private static IElement FindSwitch(IRenderedComponent<PushTypesView> cut, NotificationType type) =>
        cut.FindAll(SwitchSelector)[Array.IndexOf(DisplayOrder, type)];

    private string Localize(string key) =>
        Services.GetRequiredService<IStringLocalizer<AppStrings>>()[key].Value;
}
