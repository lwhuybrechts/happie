using Bunit;
using Happie.Shared.Contracts;
using Happie.Web.Http;
using Happie.Web.Pages;
using Happie.Web.Resources;
using Happie.Web.Services;
using Happie.Web.Tests.Helpers;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Moq;

namespace Happie.Web.Tests.Pages;

public class PublicDishesPageTests : BunitContext
{
    private readonly Mock<IPublicDishApiClient> _publicDishApiMock = new();
    private readonly Mock<IConnectivityService> _connectivityMock = new();

    public PublicDishesPageTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        _connectivityMock.Setup(x => x.IsOnline).Returns(true);

        Services.AddSingleton(_publicDishApiMock.Object);
        Services.AddSingleton(_connectivityMock.Object);
        Services.AddSingleton<IStringLocalizer<AppStrings>>(new EnglishStringLocalizer());
    }

    [Fact]
    public void Render_FirstPageWithNextToken_ShowsEntriesAndLoadMoreButton()
    {
        // Arrange.
        SetupGetPublicDishes(null, null, PublicDishTestData.CreatePage("page2", PublicDishTestData.CreateEntry("Lasagna"), PublicDishTestData.CreateEntry("Soup")));

        // Act.
        var cut = Render<PublicDishesPage>();

        // Assert.
        Assert.Equal(["Lasagna", "Soup"], cut.FindAll(".public-dish-entry__description").Select(x => x.TextContent).ToList());
        Assert.NotEmpty(cut.FindAll("button.public-dishes-page__load-more"));
    }

    [Fact]
    public void LoadMore_Clicked_AppendsNextPageAndHidesButtonWithoutToken()
    {
        // Arrange.
        SetupGetPublicDishes(null, null, PublicDishTestData.CreatePage("page2", PublicDishTestData.CreateEntry("Lasagna")));
        SetupGetPublicDishes(null, "page2", PublicDishTestData.CreatePage(null, PublicDishTestData.CreateEntry("Soup")));
        var cut = Render<PublicDishesPage>();

        // Act.
        cut.Find("button.public-dishes-page__load-more").Click();

        // Assert.
        cut.WaitForAssertion(() =>
        {
            Assert.Equal(["Lasagna", "Soup"], cut.FindAll(".public-dish-entry__description").Select(x => x.TextContent).ToList());
            Assert.Empty(cut.FindAll("button.public-dishes-page__load-more"));
        });
    }

    [Fact]
    public void Search_TextEntered_PassesSearchTextToApi()
    {
        // Arrange.
        SetupGetPublicDishes(null, null, PublicDishTestData.CreatePage(null, PublicDishTestData.CreateEntry("Lasagna")));
        SetupGetPublicDishes("pizza", null, PublicDishTestData.CreatePage(null, PublicDishTestData.CreateEntry("Pizza")));
        var cut = Render<PublicDishesPage>();

        // Act.
        cut.Find("input.public-dishes-page__search").Input("  pizza ");

        // Assert.
        cut.WaitForAssertion(
            () => _publicDishApiMock.Verify(x => x.GetPublicDishesAsync("pizza", 20, null), Times.Once),
            TimeSpan.FromSeconds(3));
    }

    [Fact]
    public void Render_NoEntries_ShowsEmptyMessage()
    {
        // Arrange.
        SetupGetPublicDishes(null, null, PublicDishTestData.CreatePage(null));

        // Act.
        var cut = Render<PublicDishesPage>();

        // Assert.
        Assert.Equal("No other household shares dishes that you do not have yet.", cut.Find(".public-dishes-page__message").TextContent);
    }

    [Fact]
    public void Render_Loaded_HasNoInfoButton()
    {
        // Arrange.
        SetupGetPublicDishes(null, null, PublicDishTestData.CreatePage(null, PublicDishTestData.CreateEntry("Lasagna")));

        // Act.
        var cut = Render<PublicDishesPage>();

        // Assert.
        Assert.Empty(cut.FindAll(".public-dishes-page__info-btn"));
    }

    [Fact]
    public void Render_Loaded_ShowsShareNoteAtBottom()
    {
        // Arrange.
        SetupGetPublicDishes(null, null, PublicDishTestData.CreatePage(null, PublicDishTestData.CreateEntry("Lasagna")));

        // Act.
        var cut = Render<PublicDishesPage>();

        // Assert.
        Assert.Equal(
            "This page shows dishes that other households share and that you don't have yet. You can share your own dishes with other households with the switch at the top of the dish's page.",
            cut.Find(".public-dishes-page__info .public-dishes-page__info-note").TextContent);
    }

    [Fact]
    public void Copy_Succeeded_NavigatesToDetailsPageOfNewDish()
    {
        // Arrange.
        var copiedDish = new SavedDishDto(Guid.NewGuid(), "Lasagna");
        SetupGetPublicDishes(null, null, PublicDishTestData.CreatePage(null, PublicDishTestData.CreateEntry("Lasagna")));
        _publicDishApiMock
            .Setup(x => x.GetPublicVariantsAsync(It.IsAny<Guid>()))
            .ReturnsAsync(new PublicDishApiResult<DishVariantsResponse>(
                PublicDishApiOutcome.Success,
                new DishVariantsResponse(Guid.NewGuid(), false, [PublicDishTestData.CreateGroup(PublicDishTestData.CreateContent("Lasagna"))])));
        _publicDishApiMock
            .Setup(x => x.CopyAsync(It.IsAny<CopyPublicDishRequest>()))
            .ReturnsAsync(new PublicDishApiResult<SavedDishDto>(PublicDishApiOutcome.Success, copiedDish));
        var cut = Render<PublicDishesPage>();
        cut.Find("button.public-dish-entry").Click();
        cut.WaitForElement("button.modal-btn--primary");

        // Act.
        cut.Find("button.modal-btn--primary").Click();

        // Assert.
        cut.WaitForAssertion(() => Assert.EndsWith(
            $"/saved-dishes/{copiedDish.Id}",
            Services.GetRequiredService<NavigationManager>().Uri));
    }

    [Fact]
    public void Render_Offline_ShowsBannerAndNoSearchBox()
    {
        // Arrange.
        _connectivityMock.Setup(x => x.IsOnline).Returns(false);

        // Act.
        var cut = Render<PublicDishesPage>();

        // Assert.
        Assert.Empty(cut.FindAll("input.public-dishes-page__search"));
        Assert.NotEmpty(cut.FindAll(".public-dishes-page__offline-banner"));
    }

    private void SetupGetPublicDishes(string? search, string? pageToken, PublicDishPageResponse returns)
    {
        _publicDishApiMock
            .Setup(x => x.GetPublicDishesAsync(search, It.IsAny<int?>(), pageToken))
            .ReturnsAsync(returns);
    }
}
