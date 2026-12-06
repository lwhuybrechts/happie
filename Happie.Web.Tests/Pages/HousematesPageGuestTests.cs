using System.Net;
using Bunit;
using Happie.Shared.Contracts;
using Happie.Web.Pages;
using Happie.Web.Resources;
using Happie.Web.Services;
using Happie.Web.Services.Caching;
using Happie.Web.Tests.Helpers;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.JSInterop;
using Moq;
using RichardSzalay.MockHttp;
using MockHttp = RichardSzalay.MockHttp.MockHttpMessageHandler;

namespace Happie.Web.Tests.Pages;

public class HousematesPageGuestTests : BunitContext
{
    private readonly MockHttp _mockHttp = new();
    private readonly Mock<IStringLocalizer<AppStrings>> _localizerMock = new();
    private readonly Mock<IConnectivityService> _connectivityMock = new();
    private readonly Mock<ICachedApiClient> _cachedApiMock = new();

    private static readonly Guid GuestId = Guid.NewGuid();

    public HousematesPageGuestTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;

        SetupLocalizer();
        _connectivityMock.Setup(x => x.IsOnline).Returns(true);

        var httpClient = _mockHttp.ToHttpClient();
        httpClient.BaseAddress = new Uri("http://localhost/api/");
        Services.AddSingleton(httpClient);

        Services.AddSingleton(_localizerMock.Object);
        Services.AddSingleton(_connectivityMock.Object);
        Services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        Services.AddSingleton(new Mock<ICacheStore>().Object);
        Services.AddSingleton(_cachedApiMock.Object);

        Services.AddSingleton(serviceProvider =>
            new LocaleService(serviceProvider.GetRequiredService<IJSRuntime>()));
        Services.AddScoped(serviceProvider =>
            new ActiveHousemateService(serviceProvider.GetRequiredService<IJSRuntime>()));
        Services.AddScoped<SessionService>();
        Services.AddSingleton(serviceProvider =>
            new PushNotificationService(
                serviceProvider.GetRequiredService<IJSRuntime>(),
                serviceProvider.GetRequiredService<HttpClient>(),
                serviceProvider.GetRequiredService<LocaleService>(),
                serviceProvider.GetRequiredService<IConfiguration>(),
                NullLogger<PushNotificationService>.Instance));
        Services.AddSingleton(new SyncToastState(new FakeDelayService()));
    }

    [Fact]
    public void Render_GuestSession_ShowsOwnProfileFollowedByHousemates()
    {
        // Arrange.
        SetupGuestSession();
        SetupHousemates();

        // Act.
        var cut = Render<HousematesPage>();
        cut.WaitForState(() => cut.FindAll(".housemates-page__item").Count > 0, TimeSpan.FromSeconds(5));

        // Assert.
        var names = cut.FindAll(".housemates-page__name").Select(x => x.TextContent).ToList();
        Assert.Equal(new List<string> { "Alice", "Bob", "Carol" }, names);
    }

    [Fact]
    public void Render_GuestSession_OffersOnlyOwnColorControl()
    {
        // Arrange.
        SetupGuestSession();
        SetupHousemates();

        // Act.
        var cut = Render<HousematesPage>();
        cut.WaitForState(() => cut.FindAll(".housemates-page__item").Count > 0, TimeSpan.FromSeconds(5));

        // Assert.
        var controls = cut.FindAll(".housemates-page__add-btn, .housemates-page__icon-btn").Count;
        Assert.Equal(1, controls);
    }

    [Fact]
    public void Render_GuestSession_MarksOtherHousematesReadOnly()
    {
        // Arrange.
        SetupGuestSession();
        SetupHousemates();

        // Act.
        var cut = Render<HousematesPage>();
        cut.WaitForState(() => cut.FindAll(".housemates-page__item").Count > 0, TimeSpan.FromSeconds(5));

        // Assert.
        var readOnlyNames = cut.FindAll(".housemates-page__item--readonly .housemates-page__name").Select(x => x.TextContent).ToList();
        Assert.Equal(new List<string> { "Bob", "Carol" }, readOnlyNames);
    }

    [Fact]
    public void Render_HousemateSession_ShowsAllHousemates()
    {
        // Arrange.
        SetupHousemates();
        SetupGetGuests();

        // Act.
        var cut = Render<HousematesPage>();
        cut.WaitForState(() => cut.FindAll(".housemates-page__item").Count > 0, TimeSpan.FromSeconds(5));

        // Assert.
        Assert.Equal(2, cut.FindAll(".housemates-page__item").Count);
    }

    private void SetupGuestSession()
    {
        JSInterop.Setup<string?>("localStorage.getItem", "activeHousemateId").SetResult(GuestId.ToString());
        JSInterop.Setup<string?>("localStorage.getItem", "activeHousemateName").SetResult("Alice");
        JSInterop.Setup<string?>("localStorage.getItem", "activeHousemateColor").SetResult("#FF0000");
        JSInterop.Setup<string?>("localStorage.getItem", ActiveHousemateService.RoleStorageKey).SetResult(ActiveHousemateService.GuestRole);
    }

    private void SetupHousemates()
    {
        var housemates = new List<HousemateDto>
        {
            new(Guid.NewGuid(), "Bob", "#00FF00"),
            new(Guid.NewGuid(), "Carol", "#0000FF"),
        };

        _mockHttp
            .When(HttpMethod.Get, "http://localhost/api/housemates")
            .Respond("application/json", System.Text.Json.JsonSerializer.Serialize(housemates));
    }

    private void SetupGetGuests()
    {
        _cachedApiMock
            .Setup(x => x.GetGuestsAsync())
            .ReturnsAsync(new GuestsFetchResult(new List<GuestDto>(), false, false));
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
}
