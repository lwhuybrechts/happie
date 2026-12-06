using Bunit;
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

/// <summary>Tests the comments and history of <see cref="DayPlanPage"/> in guest and housemate sessions.</summary>
public class DayPlanPageGuestTests : BunitContext
{
    private readonly Mock<ICachedApiClient> _cachedApiMock = new();
    private readonly Mock<ISyncService> _syncServiceMock = new();
    private readonly Mock<IConnectivityService> _connectivityServiceMock = new();
    private readonly Mock<IAppFocusService> _appFocusServiceMock = new();
    private readonly Mock<IStringLocalizer<AppStrings>> _localizerMock = new();
    private readonly Guid _guestId = Guid.NewGuid();

    public DayPlanPageGuestTests()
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
    public void Render_GuestSessionAttending_ShowsCommentsAndHidesHistory()
    {
        // Arrange.
        SetupGuestSession();
        SetupDayPlans(guestAttends: true);

        // Act.
        var cut = RenderTodayAndWait();

        // Assert.
        Assert.NotEmpty(cut.FindAll(".swipe-carousel__panel--active .comments-section"));
        Assert.Empty(cut.FindAll(".history-section"));
    }

    [Fact]
    public void Render_GuestSessionNotAttending_HidesCommentsAndHistory()
    {
        // Arrange.
        SetupGuestSession();
        SetupDayPlans(guestAttends: false);

        // Act.
        var cut = RenderTodayAndWait();

        // Assert.
        Assert.Empty(cut.FindAll(".comments-section"));
        Assert.Empty(cut.FindAll(".history-section"));
    }

    [Fact]
    public void Render_HousemateSession_ShowsCommentsAndHistory()
    {
        // Arrange.
        SetupHousemateSession();
        SetupDayPlans(guestAttends: false);

        // Act.
        var cut = RenderTodayAndWait();

        // Assert.
        Assert.NotEmpty(cut.FindAll(".swipe-carousel__panel--active .comments-section"));
        Assert.NotEmpty(cut.FindAll(".swipe-carousel__panel--active .history-section"));
    }

    private IRenderedComponent<DayPlanPage> RenderTodayAndWait()
    {
        var today = DateOnly.FromDateTime(DateTime.Today).ToString("yyyy-MM-dd");
        var cut = Render<DayPlanPage>(parameters => parameters.Add(x => x.Date, today));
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

    private void SetupDayPlans(bool guestAttends)
    {
        _cachedApiMock
            .Setup(x => x.GetDayPlanAsync(It.IsAny<string>()))
            .Returns((string date) =>
                Task.FromResult(new DayPlanFetchResult(CreateDayPlan(DateOnly.ParseExact(date, "yyyy-MM-dd"), guestAttends), false, false, null)));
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

    private DayPlanResponse CreateDayPlan(DateOnly date, bool guestAttends) =>
        new(
            date,
            null,
            new List<AttendanceDto>
            {
                new(Guid.NewGuid(), "Alice", HousemateColors.Palette[0], AttendanceStatus.Unknown, false),
            },
            new List<CommentDto>(),
            new List<HistoryEntryDto>(),
            guestAttends
                ? new List<AttendanceDto> { new(_guestId, "Gina", HousemateColors.Palette[1], AttendanceStatus.EatingIn, false) }
                : new List<AttendanceDto>());
}
