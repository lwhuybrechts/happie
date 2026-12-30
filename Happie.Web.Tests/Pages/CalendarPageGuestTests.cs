using Bunit;
using Bunit.TestDoubles;
using Happie.Shared.Contracts;
using Happie.Web.Components;
using Happie.Web.Pages;
using Happie.Web.Resources;
using Happie.Web.Services;
using Happie.Web.Services.Caching;
using Happie.Web.Tests.Helpers;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Microsoft.JSInterop;
using Moq;

namespace Happie.Web.Tests.Pages;

/// <summary>Tests the indicators and taps of <see cref="CalendarPage"/> and <see cref="CalendarGrid"/> for past days in a guest session.</summary>
public class CalendarPageGuestTests : BunitContext
{
    private readonly Mock<ICachedApiClient> _cachedApiMock = new();
    private readonly Mock<IConnectivityService> _connectivityServiceMock = new();
    private readonly Mock<IAppFocusService> _appFocusServiceMock = new();
    private readonly Mock<IStringLocalizer<AppStrings>> _localizerMock = new();

    public CalendarPageGuestTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;

        SetupLocalizer();
        _connectivityServiceMock.Setup(x => x.IsOnline).Returns(true);

        Services.AddSingleton(_cachedApiMock.Object);
        Services.AddSingleton(_connectivityServiceMock.Object);
        Services.AddSingleton(_appFocusServiceMock.Object);
        Services.AddSingleton(_localizerMock.Object);
        Services.AddSingleton(serviceProvider =>
            new LocaleService(serviceProvider.GetRequiredService<IJSRuntime>()));
        Services.AddSingleton(new LoadingIndicatorState(new FakeDelayService()));
        Services.AddScoped(serviceProvider =>
            new ActiveHousemateService(serviceProvider.GetRequiredService<IJSRuntime>()));
    }

    [Fact]
    public async Task Render_GuestPastMonth_ShowsIndicatorsAndTapsOnlyForReturnedDays()
    {
        // Arrange.
        var returnedDate = new DateOnly(2020, 3, 10);
        SetupCalendar(new DateOnly(2020, 3, 1), new CalendarResponse(new List<CalendarDayDto> { new(returnedDate, new List<string> { "#FF0000" }) }));
        await SetupGuestSession();

        // Act.
        var cut = Render<CalendarPage>(parameters => parameters.Add(x => x.Date, "2020-03-15"));
        cut.WaitForState(() => cut.FindAll(".calendar-grid__dot").Count > 0, TimeSpan.FromSeconds(5));

        // Assert.
        var tappableCells = cut.FindAll(".calendar-grid__cell").Where(x => x.TagName == "BUTTON").ToList();
        Assert.Single(tappableCells);
        Assert.Single(tappableCells[0].QuerySelectorAll(".calendar-grid__dot"));
    }

    [Fact]
    public async Task Click_GuestReturnedPastDay_OpensTheDayPlan()
    {
        // Arrange.
        var returnedDate = new DateOnly(2020, 3, 10);
        SetupCalendar(new DateOnly(2020, 3, 1), new CalendarResponse(new List<CalendarDayDto> { new(returnedDate, new List<string> { "#FF0000" }) }));
        await SetupGuestSession();
        var cut = Render<CalendarPage>(parameters => parameters.Add(x => x.Date, "2020-03-15"));
        cut.WaitForState(() => cut.FindAll(".calendar-grid__dot").Count > 0, TimeSpan.FromSeconds(5));
        var navigationManager = (BunitNavigationManager)Services.GetRequiredService<NavigationManager>();

        // Act.
        await cut.Find("button.calendar-grid__cell").ClickAsync();

        // Assert.
        Assert.EndsWith("/day/2020-03-10", navigationManager.History.Last().Uri);
    }

    [Fact]
    public void Render_GridDisablingUnreturnedPastDays_RendersUnreturnedPastDaysWithoutButtonOrDots()
    {
        // Arrange.
        var returnedDate = new DateOnly(2020, 3, 10);
        var days = new List<CalendarDayDto> { new(returnedDate, new List<string> { "#FF0000", "#00FF00" }) };

        // Act.
        var cut = Render<CalendarGrid>(parameters => parameters
            .Add(x => x.Days, days)
            .Add(x => x.ViewedMonth, new DateOnly(2020, 3, 1))
            .Add(x => x.DisableUnreturnedPastDays, true));

        // Assert.
        var disabledCells = cut.FindAll(".calendar-grid__cell--disabled");
        var buttons = cut.FindAll("button.calendar-grid__cell");
        Assert.True(buttons.Count == 1 && cut.FindAll(".calendar-grid__dot").Count == 2 && disabledCells.Count > 0 && disabledCells.All(x => x.TagName == "SPAN"));
    }

    private async Task SetupGuestSession()
    {
        var activeHousemateService = Services.GetRequiredService<ActiveHousemateService>();
        await activeHousemateService.SetActiveHousemateAsync(Guid.NewGuid(), "Gina", "#FF0000", isGuest: true);
    }

    private void SetupCalendar(DateOnly month, CalendarResponse response)
    {
        _cachedApiMock
            .Setup(x => x.GetCalendarAsync(It.IsAny<DateOnly>()))
            .Returns((DateOnly requested) =>
                Task.FromResult(new CalendarFetchResult(
                    requested == month ? response : new CalendarResponse(new List<CalendarDayDto>()), false, false, null)));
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
