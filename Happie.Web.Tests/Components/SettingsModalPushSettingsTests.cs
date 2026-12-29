using Bunit;
using Happie.Web.Components;
using Happie.Web.Resources;
using Happie.Web.Services;
using Happie.Web.Tests.Helpers;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;

namespace Happie.Web.Tests.Components;

public class SettingsModalPushSettingsTests : BunitContext
{
    private readonly PushSettingsTestServices _services;

    public SettingsModalPushSettingsTests()
    {
        this.RegisterSettingsServices();
        _services = PushSettingsTestServices.Register(this);
        _services.SetupPushStatus("granted", "https://push.example/endpoint");
        _services.SetupLoadPreferences(PushSettingsTestServices.CreatePreferences());
    }

    [Fact]
    public void Render_Open_ShowsPushNotificationsEntry()
    {
        // Arrange & Act.
        var cut = RenderModal();

        // Assert.
        Assert.Equal(Localize("Settings_PushNotifications"), cut.Find(".settings-modal__entry").TextContent.Trim());
    }

    [Fact]
    public async Task Render_GuestSession_ShowsPushNotificationsEntry()
    {
        // Arrange.
        await SetupGuestSessionAsync();

        // Act.
        var cut = RenderModal();

        // Assert.
        Assert.Single(cut.FindAll(".settings-modal__entry"));
    }

    [Fact]
    public void Click_PushEntry_OpensMenuWithTwoEntriesAndBackButton()
    {
        // Arrange.
        var cut = RenderModal();

        // Act.
        cut.Find(".settings-modal__entry").Click();

        // Assert.
        cut.WaitForAssertion(() => Assert.Equal(
            (Localize("PushSettings_Title"), 2, Localize("PushSettings_BackAriaLabel")),
            (cut.Find(".modal-shell__title").TextContent.Trim(),
                cut.FindAll(".settings-modal__entry").Count,
                cut.Find(".settings-modal__back-btn").GetAttribute("aria-label"))));
    }

    [Fact]
    public void Click_PushEntry_HidesLogoutButtonAndFooter()
    {
        // Arrange.
        var cut = RenderModal();

        // Act.
        cut.Find(".settings-modal__entry").Click();

        // Assert.
        cut.WaitForAssertion(() => Assert.Equal(
            (0, 0),
            (cut.FindAll(".modal-btn--danger").Count, cut.FindAll(".modal-shell__footer").Count)));
    }

    [Fact]
    public void Click_DeviceEntry_OpensDeviceViewWithBackButton()
    {
        // Arrange.
        var cut = RenderModal();
        OpenPushMenu(cut);

        // Act.
        cut.Find(".settings-modal__entry--push-device").Click();

        // Assert.
        cut.WaitForAssertion(() => Assert.Equal(
            (Localize("PushDevice_Title"), 1, 0, Localize("PushMenu_BackAriaLabel")),
            (cut.Find(".modal-shell__title").TextContent.Trim(),
                cut.FindComponents<PushDeviceView>().Count,
                cut.FindComponents<PushTypesView>().Count,
                cut.Find(".settings-modal__back-btn").GetAttribute("aria-label"))));
    }

    [Fact]
    public void Click_TypesEntry_OpensTypesViewWithBackButton()
    {
        // Arrange.
        var cut = RenderModal();
        OpenPushMenu(cut);

        // Act.
        cut.Find(".settings-modal__entry--push-types").Click();

        // Assert.
        cut.WaitForAssertion(() => Assert.Equal(
            (Localize("PushTypes_Title"), 0, 1, Localize("PushMenu_BackAriaLabel")),
            (cut.Find(".modal-shell__title").TextContent.Trim(),
                cut.FindComponents<PushDeviceView>().Count,
                cut.FindComponents<PushTypesView>().Count,
                cut.Find(".settings-modal__back-btn").GetAttribute("aria-label"))));
    }

    [Fact]
    public async Task Click_TypesEntry_GuestSession_ShowsTypeToggles()
    {
        // Arrange.
        await SetupGuestSessionAsync();
        var cut = RenderModal();
        OpenPushMenu(cut);

        // Act.
        cut.Find(".settings-modal__entry--push-types").Click();

        // Assert.
        cut.WaitForAssertion(() => Assert.Equal(8, cut.FindAll("button[role='switch']").Count));
    }

    [Theory]
    [InlineData(".settings-modal__entry--push-device")]
    [InlineData(".settings-modal__entry--push-types")]
    public void Click_BackButton_FromDeviceOrTypesView_ReturnsToMenu(string entrySelector)
    {
        // Arrange.
        var cut = RenderModal();
        OpenPushMenu(cut);
        cut.Find(entrySelector).Click();

        // Act.
        cut.Find(".settings-modal__back-btn").Click();

        // Assert.
        cut.WaitForAssertion(() => Assert.Equal(
            (Localize("PushSettings_Title"), 2, 0),
            (cut.Find(".modal-shell__title").TextContent.Trim(),
                cut.FindAll(".settings-modal__entry").Count,
                cut.FindAll(".push-settings").Count)));
    }

    [Fact]
    public void Click_BackButton_FromMenu_ReturnsToMainSettingsWithLogoutButton()
    {
        // Arrange.
        var cut = RenderModal();
        OpenPushMenu(cut);

        // Act.
        cut.Find(".settings-modal__back-btn").Click();

        // Assert.
        cut.WaitForAssertion(() => Assert.Equal(
            (Localize("Settings_Title"), 1, 1),
            (cut.Find(".modal-shell__title").TextContent.Trim(),
                cut.FindAll(".settings-modal__entry").Count,
                cut.FindAll(".modal-btn--danger").Count)));
    }

    private static void OpenPushMenu(IRenderedComponent<SettingsModal> cut)
    {
        cut.Find(".settings-modal__entry").Click();
        cut.WaitForState(() => cut.FindAll(".settings-modal__entry--push-device").Count == 1);
    }
    private IRenderedComponent<SettingsModal> RenderModal()
    {
        return Render<SettingsModal>(parameters => parameters
            .Add(x => x.IsOpen, true)
            .Add(x => x.OnClose, EventCallback.Factory.Create(this, () => { })));
    }

    private async Task SetupGuestSessionAsync()
    {
        var activeHousemateService = Services.GetRequiredService<ActiveHousemateService>();
        await activeHousemateService.SetActiveHousemateAsync(Guid.NewGuid(), "Guest", "#FF0000", isGuest: true);
    }

    private string Localize(string key) =>
        Services.GetRequiredService<IStringLocalizer<AppStrings>>()[key].Value;
}
