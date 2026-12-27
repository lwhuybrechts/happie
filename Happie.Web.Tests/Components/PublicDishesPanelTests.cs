using Bunit;
using Happie.Shared.Contracts;
using Happie.Web.Components;
using Happie.Web.Http;
using Happie.Web.Resources;
using Happie.Web.Services;
using Happie.Web.Tests.Helpers;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Moq;

namespace Happie.Web.Tests.Components;

public class PublicDishesPanelTests : BunitContext
{
    private readonly Mock<IPublicDishApiClient> _publicDishApiMock = new();
    private readonly Mock<IConnectivityService> _connectivityMock = new();

    public PublicDishesPanelTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        _connectivityMock.Setup(x => x.IsOnline).Returns(true);

        Services.AddSingleton(_publicDishApiMock.Object);
        Services.AddSingleton(_connectivityMock.Object);
        Services.AddSingleton<IStringLocalizer<AppStrings>>(new EnglishStringLocalizer());
    }

    [Fact]
    public void Render_WithEntries_ShowsEntryDescriptionAndHouseholdCount()
    {
        // Arrange.
        SetupGetPublicDishes(PublicDishTestData.CreatePage(null, PublicDishTestData.CreateEntry("Lasagna", 3)));

        // Act.
        var cut = Render<PublicDishesPanel>();

        // Assert.
        Assert.Equal(
            ["Lasagna", "Used by 3 households"],
            cut.Find(".public-dish-entry").Children.Select(x => x.TextContent).ToList());
    }

    [Fact]
    public void Render_NextPageTokenSet_ShowsShowAllLink()
    {
        // Arrange.
        SetupGetPublicDishes(PublicDishTestData.CreatePage("token", PublicDishTestData.CreateEntry("Lasagna")));

        // Act.
        var cut = Render<PublicDishesPanel>();

        // Assert.
        Assert.Equal("public-dishes", cut.Find("a.public-dishes-panel__show-all").GetAttribute("href"));
    }

    [Fact]
    public void Render_NoNextPageToken_HidesShowAllLink()
    {
        // Arrange.
        SetupGetPublicDishes(PublicDishTestData.CreatePage(null, PublicDishTestData.CreateEntry("Lasagna")));

        // Act.
        var cut = Render<PublicDishesPanel>();

        // Assert.
        Assert.Empty(cut.FindAll("a.public-dishes-panel__show-all"));
    }

    [Fact]
    public void Render_NoEntries_RendersNoPanel()
    {
        // Arrange.
        SetupGetPublicDishes(PublicDishTestData.CreatePage(null));

        // Act.
        var cut = Render<PublicDishesPanel>();

        // Assert.
        Assert.Empty(cut.FindAll(".public-dishes-panel"));
    }

    [Fact]
    public void Render_Offline_RendersNoPanelAndDoesNotCallApi()
    {
        // Arrange.
        _connectivityMock.Setup(x => x.IsOnline).Returns(false);

        // Act.
        var cut = Render<PublicDishesPanel>();

        // Assert.
        Assert.False(cut.FindAll(".public-dishes-panel").Count > 0
            || _publicDishApiMock.Invocations.Any(x => x.Method.Name == nameof(IPublicDishApiClient.GetPublicDishesAsync)));
    }

    [Fact]
    public void Render_WhileLoading_ShowsLoadingDots()
    {
        // Arrange.
        var completionSource = new TaskCompletionSource<PublicDishPageResponse>();
        _publicDishApiMock
            .Setup(x => x.GetPublicDishesAsync(It.IsAny<string?>(), It.IsAny<int?>(), It.IsAny<string?>()))
            .Returns(completionSource.Task);

        // Act.
        var cut = Render<PublicDishesPanel>();

        // Assert.
        Assert.Single(cut.FindComponents<LoadingDots>());
    }

    [Fact]
    public void Render_LoadFails_ShowsErrorAlert()
    {
        // Arrange.
        _publicDishApiMock
            .Setup(x => x.GetPublicDishesAsync(It.IsAny<string?>(), It.IsAny<int?>(), It.IsAny<string?>()))
            .ThrowsAsync(new HttpRequestException());

        // Act.
        var cut = Render<PublicDishesPanel>();

        // Assert.
        Assert.Equal("Failed to load public dishes. Please try again.", cut.Find("[role=alert]").TextContent);
    }

    [Fact]
    public void Copy_Succeeded_NavigatesToDetailsPageOfNewDish()
    {
        // Arrange.
        var copiedDish = new SavedDishDto(Guid.NewGuid(), "Lasagna");
        SetupGetPublicDishes(PublicDishTestData.CreatePage(null, PublicDishTestData.CreateEntry("Lasagna")));
        SetupGetPublicVariants(PublicDishTestData.CreateGroup(PublicDishTestData.CreateContent("Lasagna")));
        SetupCopy(copiedDish);
        var cut = Render<PublicDishesPanel>();
        cut.Find("button.public-dish-entry").Click();
        cut.WaitForElement("button.modal-btn--primary");

        // Act.
        cut.Find("button.modal-btn--primary").Click();

        // Assert.
        cut.WaitForAssertion(() => Assert.EndsWith(
            $"/saved-dishes/{copiedDish.Id}",
            Services.GetRequiredService<NavigationManager>().Uri));
    }

    private void SetupGetPublicVariants(DishVariantGroupDto group)
    {
        _publicDishApiMock
            .Setup(x => x.GetPublicVariantsAsync(It.IsAny<Guid>()))
            .ReturnsAsync(new PublicDishApiResult<DishVariantsResponse>(
                PublicDishApiOutcome.Success,
                new DishVariantsResponse(Guid.NewGuid(), false, [group])));
    }

    private void SetupCopy(SavedDishDto returns)
    {
        _publicDishApiMock
            .Setup(x => x.CopyAsync(It.IsAny<CopyPublicDishRequest>()))
            .ReturnsAsync(new PublicDishApiResult<SavedDishDto>(PublicDishApiOutcome.Success, returns));
    }

    private void SetupGetPublicDishes(PublicDishPageResponse returns)
    {
        _publicDishApiMock
            .Setup(x => x.GetPublicDishesAsync(It.IsAny<string?>(), It.IsAny<int?>(), It.IsAny<string?>()))
            .ReturnsAsync(returns);
    }
}
