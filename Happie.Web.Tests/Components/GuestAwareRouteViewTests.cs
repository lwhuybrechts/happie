using System.Reflection;
using Bunit;
using Bunit.TestDoubles;
using Happie.Web.Components;
using Happie.Web.Pages;
using Happie.Web.Services;
using Happie.Web.Tests.Helpers;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;

namespace Happie.Web.Tests.Components;

public class GuestAwareRouteViewTests : BunitContext
{
    public GuestAwareRouteViewTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;

        Services.AddScoped(serviceProvider =>
            new ActiveHousemateService(serviceProvider.GetRequiredService<IJSRuntime>()));
    }

    [Fact]
    public async Task Render_GuestOnPageWithoutAllowGuests_RendersNothing()
    {
        // Arrange.
        await InitializeSessionAsync(ActiveHousemateService.GuestRole);

        // Act.
        var cut = RenderRouteView(typeof(GuestDeniedTestPage));

        // Assert.
        Assert.Empty(cut.FindAll(".test-page"));
    }

    [Fact]
    public async Task Render_GuestOnPageWithoutAllowGuests_RedirectsToTodaysDayPlan()
    {
        // Arrange.
        await InitializeSessionAsync(ActiveHousemateService.GuestRole);
        var today = DateOnly.FromDateTime(DateTime.Today).ToString("yyyy-MM-dd");

        // Act.
        RenderRouteView(typeof(GuestDeniedTestPage));

        // Assert.
        var navigationManager = (BunitNavigationManager)Services.GetRequiredService<NavigationManager>();
        Assert.EndsWith($"/day/{today}", navigationManager.History.Last().Uri);
    }

    [Fact]
    public async Task Render_GuestOnPageWithAllowGuests_RendersPage()
    {
        // Arrange.
        await InitializeSessionAsync(ActiveHousemateService.GuestRole);

        // Act.
        var cut = RenderRouteView(typeof(GuestAllowedTestPage));

        // Assert.
        Assert.Single(cut.FindAll(".test-page"));
    }

    [Fact]
    public async Task Render_HousemateOnPageWithoutAllowGuests_RendersPage()
    {
        // Arrange.
        await InitializeSessionAsync(null);

        // Act.
        var cut = RenderRouteView(typeof(GuestDeniedTestPage));

        // Assert.
        Assert.Single(cut.FindAll(".test-page"));
    }

    [Fact]
    public void RealPages_DeclareAllowGuestsOnlyOnGuestPages()
    {
        // Arrange.
        var expectedGuestPages = new List<string>
        {
            nameof(CalendarPage),
            nameof(DayPlanPage),
            nameof(HousematesPage),
            nameof(LoginPage),
            nameof(PushHelpPage),
        };

        // Act.
        var guestPages = typeof(App).Assembly.GetTypes()
            .Where(x => x.GetCustomAttributes<RouteAttribute>().Any() && x.IsDefined(typeof(AllowGuestsAttribute)))
            .Select(x => x.Name)
            .OrderBy(x => x)
            .ToList();

        // Assert.
        Assert.Equal(expectedGuestPages, guestPages);
    }

    private IRenderedComponent<GuestAwareRouteView> RenderRouteView(Type pageType)
    {
        var routeData = new RouteData(pageType, new Dictionary<string, object?>());

        return Render<GuestAwareRouteView>(parameters => parameters.Add(x => x.RouteData, routeData));
    }

    private async Task InitializeSessionAsync(string? role)
    {
        JSInterop.Setup<string?>("localStorage.getItem", ActiveHousemateService.RoleStorageKey).SetResult(role);
        await Services.GetRequiredService<ActiveHousemateService>().InitializeAsync();
    }
}
