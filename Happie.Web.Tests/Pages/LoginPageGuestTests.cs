using Bunit;
using Bunit.TestDoubles;
using Happie.Shared.Contracts;
using Happie.Web.Pages;
using Happie.Web.Resources;
using Happie.Web.Services;
using Happie.Web.Services.Caching;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Moq;
using RichardSzalay.MockHttp;
using MockHttp = RichardSzalay.MockHttp.MockHttpMessageHandler;

namespace Happie.Web.Tests.Pages;

public class LoginPageGuestTests : BunitContext
{
    private readonly MockHttp _mockHttp = new();
    private readonly Mock<IStringLocalizer<AppStrings>> _localizerMock = new();
    private readonly Mock<IConnectivityService> _connectivityServiceMock = new();

    public LoginPageGuestTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;

        SetupLocalizer();
        _connectivityServiceMock.Setup(x => x.IsOnline).Returns(true);

        var httpClient = _mockHttp.ToHttpClient();
        httpClient.BaseAddress = new Uri("http://localhost/api/");
        Services.AddSingleton(httpClient);

        Services.AddSingleton(_localizerMock.Object);
        Services.AddScoped<LocaleService>();
        Services.AddScoped<ActiveHousemateService>();
        Services.AddSingleton(new Mock<ICacheStore>().Object);
        Services.AddSingleton(_connectivityServiceMock.Object);
        Services.AddScoped<SessionService>();
        Services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        Services.AddScoped<VersionTracker>();
    }

    [Fact]
    public void SubmitLoginAsync_GuestPassword_StoresPinnedPersonIdAndGuestRole()
    {
        // Arrange.
        var guest = CreateGuest();
        SetupGuestLogin(guest);
        var cut = Render<LoginPage>();
        cut.Find("input[type=password]").Change("a-guest-password");

        // Act.
        cut.Find("form").Submit();

        // Assert.
        cut.WaitForAssertion(() =>
        {
            var storedValues = JSInterop.Invocations
                .Where(x => x.Identifier == "localStorage.setItem")
                .ToDictionary(x => x.Arguments[0]?.ToString() ?? string.Empty, x => x.Arguments[1]?.ToString());

            Assert.Equal(guest.Id.ToString(), storedValues.GetValueOrDefault("activeHousemateId"));
            Assert.Equal(ActiveHousemateService.GuestRole, storedValues.GetValueOrDefault(ActiveHousemateService.RoleStorageKey));
        });
    }

    [Fact]
    public void SubmitLoginAsync_GuestPassword_NavigatesToDayPlanWithoutHousemateSelection()
    {
        // Arrange.
        SetupGuestLogin(CreateGuest());
        var cut = Render<LoginPage>();
        cut.Find("input[type=password]").Change("a-guest-password");
        var today = DateOnly.FromDateTime(DateTime.Today).ToString("yyyy-MM-dd");

        // Act.
        cut.Find("form").Submit();

        // Assert.
        cut.WaitForAssertion(() =>
        {
            var navigationManager = (BunitNavigationManager)Services.GetRequiredService<NavigationManager>();
            Assert.EndsWith($"/day/{today}", navigationManager.History.Last().Uri);
        });
    }

    private void SetupGuestLogin(GuestDto guest)
    {
        var response = new LoginResponse("guest-jwt", new List<HousemateDto>(), "guest", guest);
        _mockHttp
            .When("/api/auth/login")
            .Respond("application/json", System.Text.Json.JsonSerializer.Serialize(response));
    }

    private void SetupLocalizer()
    {
        _localizerMock
            .Setup(x => x[It.IsAny<string>()])
            .Returns((string key) => new LocalizedString(key, key));

        _localizerMock
            .Setup(x => x[It.IsAny<string>(), It.IsAny<object[]>()])
            .Returns((string key, object[] _) => new LocalizedString(key, key));
    }

    private static GuestDto CreateGuest() => new(Guid.NewGuid(), "Alice", "#FF0000", true);
}
