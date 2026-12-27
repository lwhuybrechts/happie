using System.Net;
using Bunit;
using Bunit.TestDoubles;
using Happie.Shared.Contracts;
using Happie.Web.Http;
using Happie.Web.Pages;
using Happie.Web.Resources;
using Happie.Web.Services;
using Happie.Web.Services.Caching;
using Happie.Web.Tests.Helpers;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Moq;

namespace Happie.Web.Tests.Pages;

public class DishDetailsPageTests : BunitContext
{
    private readonly Mock<ICachedApiClient> _cachedApiMock = new();
    private readonly Mock<IStringLocalizer<AppStrings>> _localizerMock = new();
    private readonly Mock<IPublicDishApiClient> _publicDishApiMock = new();
    private readonly FakeDelayService _fakeDelayService = new();
    private readonly LoadingIndicatorState _loadingIndicatorState;

    private static readonly Guid ValidDishId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");

    public DishDetailsPageTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;

        _loadingIndicatorState = new LoadingIndicatorState(_fakeDelayService);

        SetupLocalizer();

        Services.AddSingleton(_cachedApiMock.Object);
        Services.AddSingleton(_localizerMock.Object);
        Services.AddSingleton(_loadingIndicatorState);
        Services.AddSingleton(Mock.Of<IConnectivityService>(x => x.IsOnline));
        Services.AddSingleton(_publicDishApiMock.Object);

        // Register HttpClient needed by DishDetailsPage and child panels.
        this.RegisterHttpClient(HttpStatusCode.OK, new RecipeSummaryResponse(null, null, null));
    }

    [Fact]
    public void Render_WithValidDish_DisplaysDishNameAsHeading()
    {
        // Arrange.
        SetupSavedDishesCache(ValidDishId, "Spaghetti Bolognese");

        // Act.
        var cut = Render<DishDetailsPage>(parameters => parameters
            .Add(x => x.Id, ValidDishId.ToString()));

        cut.WaitForState(() => cut.FindAll(".dish-details-page__title").Count > 0, TimeSpan.FromSeconds(5));

        // Assert.
        var title = cut.Find(".dish-details-page__title");
        Assert.Equal("Spaghetti Bolognese", title.TextContent);
    }

    [Fact]
    public void Render_WhileLoading_DoesNotDisplayPageContent()
    {
        // Arrange — set up a cached API that never completes so we stay in loading state.
        var tcs = new TaskCompletionSource<SavedDishesFetchResult>();
        _cachedApiMock
            .Setup(x => x.GetSavedDishesAsync())
            .Returns(tcs.Task);

        // Act.
        var cut = Render<DishDetailsPage>(parameters => parameters
            .Add(x => x.Id, ValidDishId.ToString()));

        // Assert — the page header and title should not be rendered while loading.
        Assert.Empty(cut.FindAll(".dish-details-page__title"));
        Assert.Empty(cut.FindAll(".dish-details-page__header"));

        // Clean up.
        tcs.SetResult(new SavedDishesFetchResult(new List<SavedDishDto>(), false, false));
    }

    [Fact]
    public void Render_InvalidGuidId_NavigatesToSavedDishesPage()
    {
        // Act.
        var cut = Render<DishDetailsPage>(parameters => parameters
            .Add(x => x.Id, "not-a-guid"));

        // Assert.
        var navigationManager = Services.GetRequiredService<NavigationManager>();
        var bunitNav = (BunitNavigationManager)navigationManager;
        var lastNav = bunitNav.History.Last();
        Assert.Contains("/saved-dishes", lastNav.Uri);
    }

    [Fact]
    public void Render_DishNotFound_NavigatesToSavedDishesPage()
    {
        // Arrange — return dishes that do not include the requested ID.
        var otherDishId = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc");
        var dishes = new List<SavedDishDto> { new(otherDishId, "Other Dish") };
        _cachedApiMock
            .Setup(x => x.GetSavedDishesAsync())
            .ReturnsAsync(new SavedDishesFetchResult(dishes, false, false));

        // Act.
        var cut = Render<DishDetailsPage>(parameters => parameters
            .Add(x => x.Id, ValidDishId.ToString()));

        cut.WaitForState(() =>
        {
            var navigationManager = Services.GetRequiredService<NavigationManager>();
            var bunitNav = (BunitNavigationManager)navigationManager;
            return bunitNav.History.Any(x => x.Uri.Contains("/saved-dishes"));
        }, TimeSpan.FromSeconds(5));

        // Assert.
        var nav = Services.GetRequiredService<NavigationManager>();
        var bNav = (BunitNavigationManager)nav;
        var lastNav = bNav.History.Last();
        Assert.Contains("/saved-dishes", lastNav.Uri);
    }

    [Fact]
    public void Render_WithValidDish_StatsButtonNavigatesToStats()
    {
        // Arrange.
        SetupSavedDishesCache(ValidDishId, "Pasta Carbonara");

        // Act.
        var cut = Render<DishDetailsPage>(parameters => parameters
            .Add(x => x.Id, ValidDishId.ToString()));

        cut.WaitForState(() => cut.FindAll(".dish-details-page__stats-btn").Count > 0, TimeSpan.FromSeconds(5));

        var statsButton = cut.Find(".dish-details-page__stats-btn");
        statsButton.Click();

        // Assert.
        var navigationManager = Services.GetRequiredService<NavigationManager>();
        var bunitNav = (BunitNavigationManager)navigationManager;
        var lastNav = bunitNav.History.Last();
        Assert.Contains($"/saved-dishes/{ValidDishId}/stats", lastNav.Uri);
    }

    [Fact]
    public void ClickEditIcon_ShowsNameInputField()
    {
        // Arrange.
        SetupSavedDishesCache(ValidDishId, "Risotto");

        var cut = Render<DishDetailsPage>(parameters => parameters
            .Add(x => x.Id, ValidDishId.ToString()));

        cut.WaitForState(() => cut.FindAll(".dish-details-page__title").Count > 0, TimeSpan.FromSeconds(5));

        // Act — click the edit icon.
        OpenMenu(cut);
        cut.Find(".dish-details-page__rename-btn").Click();

        // Assert — input field should appear.
        var nameInput = cut.Find(".dish-details-page__name-input");
        Assert.NotNull(nameInput);
        Assert.Equal("Risotto", nameInput.GetAttribute("value"));
    }

    [Fact]
    public void ClickDiscardButton_RevertsToReadMode()
    {
        // Arrange.
        SetupSavedDishesCache(ValidDishId, "Risotto");

        var cut = Render<DishDetailsPage>(parameters => parameters
            .Add(x => x.Id, ValidDishId.ToString()));

        cut.WaitForState(() => cut.FindAll(".dish-details-page__title").Count > 0, TimeSpan.FromSeconds(5));

        // Enter edit mode.
        OpenMenu(cut);
        cut.Find(".dish-details-page__rename-btn").Click();

        // Act — click discard.
        var discardButton = cut.Find(".dish-details-page__icon-btn--discard");
        discardButton.Click();

        // Assert — title should be visible again, input should not be present.
        var title = cut.Find(".dish-details-page__title");
        Assert.Equal("Risotto", title.TextContent);
        Assert.Empty(cut.FindAll(".dish-details-page__name-input"));
    }

    [Fact]
    public void NameInput_BlocksAmpersandCharacter()
    {
        // Arrange.
        SetupSavedDishesCache(ValidDishId, "Risotto");

        var cut = Render<DishDetailsPage>(parameters => parameters
            .Add(x => x.Id, ValidDishId.ToString()));

        cut.WaitForState(() => cut.FindAll(".dish-details-page__title").Count > 0, TimeSpan.FromSeconds(5));

        // Enter edit mode.
        OpenMenu(cut);
        cut.Find(".dish-details-page__rename-btn").Click();

        // Act — type text containing '&'.
        var nameInput = cut.Find(".dish-details-page__name-input");
        nameInput.Input("Rice & Beans");

        // Assert — the '&' should be stripped from the input value.
        var updatedInput = cut.Find(".dish-details-page__name-input");
        Assert.Equal("Rice  Beans", updatedInput.GetAttribute("value"));
    }

    [Fact]
    public void Render_PrivateDish_ShowsSwitchOff()
    {
        // Arrange.
        SetupSavedDishesCache(ValidDishId, "Risotto");

        // Act.
        var cut = RenderPage();

        // Assert.
        Assert.Equal("false", cut.Find(".dish-details-page__switch").GetAttribute("aria-checked"));
    }

    [Fact]
    public void Render_PublicDish_ShowsSwitchOnWithoutHelpLine()
    {
        // Arrange.
        SetupSavedDishesCache(new SavedDishDto(ValidDishId, "Risotto", false, true));

        // Act.
        var cut = RenderPage();

        // Assert.
        Assert.Equal("true", cut.Find(".dish-details-page__switch").GetAttribute("aria-checked"));
        Assert.Empty(cut.FindAll(".dish-details-page__share-help"));
    }

    [Fact]
    public void ClickSwitch_PrivateDish_PublishesWithoutConfirmationAndShowsSwitchOn()
    {
        // Arrange.
        SetupSavedDishesCache(ValidDishId, "Risotto");
        SetupSetPublic(new SavedDishDto(ValidDishId, "Risotto", false, true));
        var cut = RenderPage();

        // Act.
        cut.Find(".dish-details-page__switch").Click();

        // Assert.
        cut.WaitForAssertion(() =>
        {
            _publicDishApiMock.Verify(x => x.SetPublicAsync(ValidDishId, true), Times.Once);
            Assert.Equal("true", cut.Find(".dish-details-page__switch").GetAttribute("aria-checked"));
            Assert.Empty(cut.FindAll("[role=alertdialog]"));
        });
    }

    [Fact]
    public void ClickSwitch_PublishFails_ShowsErrorLineAndKeepsSwitchOff()
    {
        // Arrange.
        SetupSavedDishesCache(ValidDishId, "Risotto");
        _publicDishApiMock
            .Setup(x => x.SetPublicAsync(ValidDishId, true))
            .ReturnsAsync(new PublicDishApiResult<SavedDishDto>(PublicDishApiOutcome.NotFound));
        var cut = RenderPage();

        // Act.
        cut.Find(".dish-details-page__switch").Click();

        // Assert.
        cut.WaitForAssertion(() =>
        {
            Assert.Contains("PublicDishes_PublishFailed", cut.Find("[role=alert]").TextContent);
            Assert.Equal("false", cut.Find(".dish-details-page__switch").GetAttribute("aria-checked"));
        });
    }

    [Fact]
    public void ClickSwitch_PublicDish_UnpublishesWithoutConfirmation()
    {
        // Arrange.
        SetupSavedDishesCache(new SavedDishDto(ValidDishId, "Risotto", false, true));
        SetupSetPublic(new SavedDishDto(ValidDishId, "Risotto", false, false));
        var cut = RenderPage();

        // Act.
        cut.Find(".dish-details-page__switch").Click();

        // Assert.
        cut.WaitForAssertion(() =>
        {
            _publicDishApiMock.Verify(x => x.SetPublicAsync(ValidDishId, false), Times.Once);
            Assert.Equal("false", cut.Find(".dish-details-page__switch").GetAttribute("aria-checked"));
            Assert.Empty(cut.FindAll("[role=alertdialog]"));
        });
    }

    [Fact]
    public void Render_Offline_DisablesSwitchDuplicateAndCompare()
    {
        // Arrange.
        Services.AddSingleton(Mock.Of<IConnectivityService>(x => !x.IsOnline));
        SetupSavedDishesCache(new SavedDishDto(ValidDishId, "Risotto", false, false, true));

        // Act.
        var cut = RenderPage();
        OpenMenu(cut);

        // Assert.
        var disabledCount = cut.FindAll(".dish-details-page__switch, .dish-details-page__duplicate-btn, .dish-details-page__compare-btn")
            .Count(x => x.HasAttribute("disabled"));
        Assert.Equal(3, disabledCount);
    }

    [Fact]
    public void ClickDuplicate_PrivateDish_OpensPromptPrefilledWithDescription()
    {
        // Arrange.
        SetupSavedDishesCache(ValidDishId, "Risotto");
        var cut = RenderPage();
        OpenMenu(cut);

        // Act.
        cut.Find(".dish-details-page__duplicate-btn").Click();

        // Assert.
        Assert.Equal("Risotto", cut.Find(".dish-details-page__duplicate-input").GetAttribute("value"));
    }

    [Fact]
    public void ConfirmDuplicate_Success_NavigatesToDetailsOfNewDish()
    {
        // Arrange.
        var newDishId = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd");
        SetupSavedDishesCache(ValidDishId, "Risotto");
        SetupDuplicate(new SavedDishDto(newDishId, "Risotto 2"));
        var cut = RenderPage();
        OpenMenu(cut);
        cut.Find(".dish-details-page__duplicate-btn").Click();
        cut.Find(".dish-details-page__duplicate-input").Input("Risotto 2");

        // Act.
        cut.Find(".modal-btn--primary").Click();

        // Assert.
        cut.WaitForAssertion(() =>
        {
            var bunitNav = (BunitNavigationManager)Services.GetRequiredService<NavigationManager>();
            Assert.EndsWith($"/saved-dishes/{newDishId}", bunitNav.History.First().Uri);
        });
    }

    [Fact]
    public void ConfirmDuplicate_DescriptionExists_ShowsConflictAndStaysOnDish()
    {
        // Arrange.
        SetupSavedDishesCache(ValidDishId, "Risotto");
        _publicDishApiMock
            .Setup(x => x.DuplicateAsync(ValidDishId, It.IsAny<string>()))
            .ReturnsAsync(new PublicDishApiResult<SavedDishDto>(PublicDishApiOutcome.AlreadyExists));
        var cut = RenderPage();
        OpenMenu(cut);
        cut.Find(".dish-details-page__duplicate-btn").Click();

        // Act.
        cut.Find(".modal-btn--primary").Click();

        // Assert.
        cut.WaitForAssertion(() => Assert.Contains("PublicDishes_DuplicateConflict", cut.Find("[role=alert]").TextContent));
    }

    [Fact]
    public void Render_DishWithDifferingVariants_ShowsCompareButton()
    {
        // Arrange.
        SetupSavedDishesCache(new SavedDishDto(ValidDishId, "Risotto", false, false, true));
        var cut = RenderPage();

        // Act.
        OpenMenu(cut);

        // Assert.
        Assert.Single(cut.FindAll(".dish-details-page__compare-btn"));
    }

    [Fact]
    public void Render_DishWithDifferingVariants_ShowsNoDotOnMenuButton()
    {
        // Arrange.
        SetupSavedDishesCache(new SavedDishDto(ValidDishId, "Risotto", false, false, true));

        // Act.
        var cut = RenderPage();

        // Assert.
        Assert.Empty(cut.FindAll(".overflow-menu__trigger .overflow-menu__dot"));
    }

    [Fact]
    public void OpenMenu_AnyDish_ShowsRenameAndDuplicateWithoutDelete()
    {
        // Arrange.
        SetupSavedDishesCache(ValidDishId, "Risotto");
        var cut = RenderPage();

        // Act.
        OpenMenu(cut);

        // Assert.
        var items = cut.FindAll(".overflow-menu__item").Select(x => x.TextContent.Trim()).ToList();
        Assert.Equal(["DishDetails_EditName", "PublicDishes_DuplicateButton"], items);
    }

    [Fact]
    public void Render_DishWithoutDifferingVariants_ShowsNoCompareButton()
    {
        // Arrange.
        SetupSavedDishesCache(ValidDishId, "Risotto");
        var cut = RenderPage();

        // Act.
        OpenMenu(cut);

        // Assert.
        Assert.Empty(cut.FindAll(".dish-details-page__compare-btn"));
    }

    private IRenderedComponent<DishDetailsPage> RenderPage()
    {
        var cut = Render<DishDetailsPage>(parameters => parameters
            .Add(x => x.Id, ValidDishId.ToString()));

        cut.WaitForState(() => cut.FindAll(".dish-details-page__title").Count > 0, TimeSpan.FromSeconds(5));
        return cut;
    }

    private static void OpenMenu(IRenderedComponent<DishDetailsPage> cut)
    {
        cut.Find(".overflow-menu__trigger").Click();
    }

    private void SetupSetPublic(SavedDishDto returns)
    {
        _publicDishApiMock
            .Setup(x => x.SetPublicAsync(returns.Id, returns.IsPublic))
            .ReturnsAsync(new PublicDishApiResult<SavedDishDto>(PublicDishApiOutcome.Success, returns));
    }

    private void SetupDuplicate(SavedDishDto returns)
    {
        _publicDishApiMock
            .Setup(x => x.DuplicateAsync(ValidDishId, returns.Description))
            .ReturnsAsync(new PublicDishApiResult<SavedDishDto>(PublicDishApiOutcome.Success, returns));
    }

    private void SetupSavedDishesCache(SavedDishDto dish)
    {
        _cachedApiMock
            .Setup(x => x.GetSavedDishesAsync())
            .ReturnsAsync(new SavedDishesFetchResult(new List<SavedDishDto> { dish }, false, false));
    }

    private void SetupSavedDishesCache(Guid dishId, string description)
    {
        SetupSavedDishesCache(new SavedDishDto(dishId, description));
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
