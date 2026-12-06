using Bunit;
using Happie.Web.Layout;
using Happie.Web.Resources;
using Happie.Web.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Microsoft.JSInterop;
using Moq;

namespace Happie.Web.Tests.Layout;

public class MobileBottomNavTests : BunitContext
{
    private readonly Mock<IStringLocalizer<AppStrings>> _localizerMock = new();

    public MobileBottomNavTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;

        SetupLocalizer();
        Services.AddSingleton(_localizerMock.Object);
        Services.AddScoped(serviceProvider =>
            new ActiveHousemateService(serviceProvider.GetRequiredService<IJSRuntime>()));
    }

    [Fact]
    public async Task Render_GuestSession_ShowsDayPlanCalendarAndHousematesEntries()
    {
        // Arrange.
        SetupStoredRole(ActiveHousemateService.GuestRole);
        await Services.GetRequiredService<ActiveHousemateService>().InitializeAsync();

        // Act.
        var cut = Render<MobileBottomNav>();

        // Assert.
        var labels = cut.FindAll(".bottom-nav__item").Select(x => x.GetAttribute("aria-label")).ToList();
        Assert.Equal(new List<string?> { "Nav_OnTheMenu", "Nav_Calendar", "Nav_Housemates" }, labels);
    }

    [Fact]
    public async Task Render_HousemateSession_ShowsAllEntries()
    {
        // Arrange.
        SetupStoredRole(null);
        await Services.GetRequiredService<ActiveHousemateService>().InitializeAsync();

        // Act.
        var cut = Render<MobileBottomNav>();

        // Assert.
        var labels = cut.FindAll(".bottom-nav__item").Select(x => x.GetAttribute("aria-label")).ToList();
        Assert.Equal(new List<string?> { "Nav_OnTheMenu", "Nav_Calendar", "Nav_SavedDishes", "Nav_Housemates" }, labels);
    }

    private void SetupStoredRole(string? role)
    {
        JSInterop.Setup<string?>("localStorage.getItem", ActiveHousemateService.RoleStorageKey).SetResult(role);
    }

    private void SetupLocalizer()
    {
        _localizerMock
            .Setup(x => x[It.IsAny<string>()])
            .Returns((string key) => new LocalizedString(key, key));
    }
}
