using Bunit;
using Happie.Shared.Contracts;
using Happie.Web.Components;
using Happie.Web.Resources;
using Happie.Web.Services.Caching;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Moq;

namespace Happie.Web.Tests.Components;

/// <summary>Tests that <see cref="DishPanel"/> shows the dish read-only in guest sessions.</summary>
public class DishPanelGuestTests : BunitContext
{
    private readonly Mock<ICachedApiClient> _cachedApiMock = new();
    private readonly Mock<IStringLocalizer<AppStrings>> _localizerMock = new();

    public DishPanelGuestTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;

        SetupLocalizer();
        SetupGetSavedDishes();

        Services.AddSingleton(_cachedApiMock.Object);
        Services.AddSingleton(_localizerMock.Object);
    }

    [Fact]
    public void Render_GuestSession_HidesEditButton()
    {
        // Arrange.
        var dish = CreateDish();

        // Act.
        var cut = RenderDishPanel(dish, isGuestSession: true);

        // Assert.
        Assert.Empty(cut.FindAll(".dish-panel__edit-btn"));
    }

    [Fact]
    public void Render_GuestSession_ShowsDishText()
    {
        // Arrange.
        var dish = CreateDish();

        // Act.
        var cut = RenderDishPanel(dish, isGuestSession: true);

        // Assert.
        Assert.Equal("Pasta", cut.Find(".dish-panel__dish-text").TextContent.Trim());
    }

    [Fact]
    public void Render_HousemateSession_ShowsEditButton()
    {
        // Arrange.
        var dish = CreateDish();

        // Act.
        var cut = RenderDishPanel(dish, isGuestSession: false);

        // Assert.
        Assert.Single(cut.FindAll(".dish-panel__edit-btn"));
    }

    [Fact]
    public void Render_GuestSessionWithoutDish_HidesEditButtonAndInputs()
    {
        // Arrange & Act.
        var cut = RenderDishPanel(null, isGuestSession: true);

        // Assert.
        Assert.Empty(cut.FindAll(".dish-panel__edit-btn, .dish-panel__input, .dish-panel__mode-toggle"));
    }

    private IRenderedComponent<DishPanel> RenderDishPanel(DishDto? dish, bool isGuestSession)
    {
        return Render<DishPanel>(parameters => parameters
            .Add(x => x.Date, "2030-01-15")
            .Add(x => x.Dish, dish)
            .Add(x => x.Attendance, new List<AttendanceDto>())
            .Add(x => x.ActingHousemateId, Guid.NewGuid())
            .Add(x => x.IsGuestSession, isGuestSession)
            .Add(x => x.OnDishChanged, EventCallback.Factory.Create<string?>(this, _ => { })));
    }

    private void SetupGetSavedDishes()
    {
        _cachedApiMock
            .Setup(x => x.GetSavedDishesAsync())
            .ReturnsAsync(new SavedDishesFetchResult(new List<SavedDishDto>(), false, false));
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

    private static DishDto CreateDish() =>
        new("Pasta", null, null, null, null, null);
}
