using Bunit;
using Bunit.TestDoubles;
using Happie.Shared.Contracts;
using Happie.Shared.Domain;
using Happie.Shared.Resources;
using Happie.Web.Pages;
using Happie.Web.Resources;
using Happie.Web.Services;
using Happie.Web.Services.Caching;
using Happie.Web.Tests.Helpers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Microsoft.JSInterop;
using Moq;

namespace Happie.Web.Tests.Pages;

/// <summary>Tests how <see cref="DayPlanPage"/> handles a day before today in guest and housemate sessions.</summary>
public class DayPlanPagePastDayTests : BunitContext
{
    private readonly Mock<ICachedApiClient> _cachedApiMock = new();
    private readonly Mock<ISyncService> _syncServiceMock = new();
    private readonly Mock<IConnectivityService> _connectivityServiceMock = new();
    private readonly Mock<IAppFocusService> _appFocusServiceMock = new();
    private readonly Mock<IStringLocalizer<AppStrings>> _localizerMock = new();
    private readonly Guid _guestId = Guid.NewGuid();

    public DayPlanPagePastDayTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;

        SetupLocalizer();
        _connectivityServiceMock.Setup(x => x.IsOnline).Returns(true);
        _cachedApiMock.Setup(x => x.IsColdCacheFetch).Returns(false);
        _cachedApiMock.Setup(x => x.HasLoadError).Returns(false);

        Services.AddSingleton(_cachedApiMock.Object);
        Services.AddSingleton(_syncServiceMock.Object);
        Services.AddSingleton(_connectivityServiceMock.Object);
        Services.AddSingleton(_appFocusServiceMock.Object);
        Services.AddSingleton(_localizerMock.Object);
        Services.AddSingleton(new LoadingIndicatorState(new FakeDelayService()));
        Services.AddSingleton(serviceProvider =>
            new LocaleService(serviceProvider.GetRequiredService<IJSRuntime>()));
        Services.AddScoped(serviceProvider =>
            new ActiveHousemateService(serviceProvider.GetRequiredService<IJSRuntime>()));
        Services.AddSingleton<SharedStringResolver>();
        Services.AddSingleton(new HttpClient { BaseAddress = new Uri("http://localhost/api/") });
    }

    [Fact]
    public void Render_GuestPastDayForbidden_RedirectsToToday()
    {
        // Arrange.
        SetupGuestSession();
        SetupForbiddenDayPlans();
        var navigationManager = (BunitNavigationManager)Services.GetRequiredService<Microsoft.AspNetCore.Components.NavigationManager>();

        // Act.
        var cut = Render<DayPlanPage>(parameters => parameters.Add(x => x.Date, PastDate()));
        cut.WaitForState(() => navigationManager.History.Count > 0, TimeSpan.FromSeconds(5));

        // Assert.
        Assert.EndsWith($"/day/{Today()}", navigationManager.History.Last().Uri);
    }

    [Fact]
    public void Render_GuestAttendedPastDay_ShowsTheDayWithoutRedirect()
    {
        // Arrange.
        SetupGuestSession();
        SetupDayPlans();
        var navigationManager = (BunitNavigationManager)Services.GetRequiredService<Microsoft.AspNetCore.Components.NavigationManager>();

        // Act.
        var cut = RenderPastDayAndWait();

        // Assert.
        Assert.Empty(navigationManager.History);
        Assert.NotEmpty(cut.FindAll(".swipe-carousel__panel--active .attendance-section"));
    }

    [Fact]
    public void Render_GuestAttendedPastDay_ShowsNoControlsThatChangeTheDay()
    {
        // Arrange.
        SetupGuestSession();
        SetupDayPlans();

        // Act.
        var cut = RenderPastDayAndWait();

        // Assert.
        var changeControls = cut.FindAll(
            ".swipe-carousel__panel--active .attendance-section__nudge-btn, "
            + ".swipe-carousel__panel--active .attendance-section__join-btn, "
            + ".swipe-carousel__panel--active .attendance-section__add-guest-btn, "
            + ".swipe-carousel__panel--active .dish-panel__edit-btn, "
            + ".swipe-carousel__panel--active .comments-section__row--clickable, "
            + ".swipe-carousel__panel--active .comments-section__bubble--placeholder");
        Assert.Empty(changeControls);
    }

    [Fact]
    public void Render_GuestAttendedPastDay_DisablesEveryChefAndStatusButton()
    {
        // Arrange.
        SetupGuestSession();
        SetupDayPlans();

        // Act.
        var cut = RenderPastDayAndWait();

        // Assert.
        var attendanceButtons = cut.FindAll(
            ".swipe-carousel__panel--active button.attendance-section__chef-btn, "
            + ".swipe-carousel__panel--active button.attendance-section__btn");
        Assert.NotEmpty(attendanceButtons);
        Assert.All(attendanceButtons, x => Assert.True(x.HasAttribute("disabled")));
    }

    [Fact]
    public void Render_HousematePastDay_ShowsAddGuestButton()
    {
        // Arrange.
        SetupHousemateSession();
        SetupDayPlans();

        // Act.
        var cut = RenderPastDayAndWait();

        // Assert.
        Assert.NotEmpty(cut.FindAll(".swipe-carousel__panel--active .attendance-section__add-guest-btn"));
    }

    private IRenderedComponent<DayPlanPage> RenderPastDayAndWait()
    {
        var cut = Render<DayPlanPage>(parameters => parameters.Add(x => x.Date, PastDate()));
        cut.WaitForState(() => cut.FindAll(".swipe-carousel__panel--active .attendance-section").Count > 0, TimeSpan.FromSeconds(5));

        return cut;
    }

    private void SetupGuestSession()
    {
        JSInterop.Setup<string?>("localStorage.getItem", ActiveHousemateService.RoleStorageKey).SetResult(ActiveHousemateService.GuestRole);
        JSInterop.Setup<string?>("localStorage.getItem", "activeHousemateId").SetResult(_guestId.ToString());
    }

    private void SetupHousemateSession()
    {
        JSInterop.Setup<string?>("localStorage.getItem", ActiveHousemateService.RoleStorageKey).SetResult(null);
        JSInterop.Setup<string?>("localStorage.getItem", "activeHousemateId").SetResult(Guid.NewGuid().ToString());
    }

    private void SetupDayPlans()
    {
        _cachedApiMock
            .Setup(x => x.GetDayPlanAsync(It.IsAny<string>()))
            .Returns((string date) =>
                Task.FromResult(new DayPlanFetchResult(CreateDayPlan(DateOnly.ParseExact(date, "yyyy-MM-dd")), false, false, null)));
    }

    private void SetupForbiddenDayPlans()
    {
        _cachedApiMock
            .Setup(x => x.GetDayPlanAsync(It.IsAny<string>()))
            .ReturnsAsync(new DayPlanFetchResult(null, true, false, null, IsForbidden: true));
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

    private static string PastDate() => DateOnly.FromDateTime(DateTime.Today).AddDays(-5).ToString("yyyy-MM-dd");

    private static string Today() => DateOnly.FromDateTime(DateTime.Today).ToString("yyyy-MM-dd");

    private DayPlanResponse CreateDayPlan(DateOnly date) =>
        new(
            date,
            null,
            new List<AttendanceDto>
            {
                new(Guid.NewGuid(), "Alice", HousemateColors.Palette[0], AttendanceStatus.Unknown, false),
            },
            new List<CommentDto>(),
            new List<HistoryEntryDto>(),
            new List<AttendanceDto> { new(_guestId, "Gina", HousemateColors.Palette[1], AttendanceStatus.EatingIn, true) });
}
