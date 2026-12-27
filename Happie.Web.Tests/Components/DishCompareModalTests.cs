using System.Text.Json;
using Bunit;
using Bunit.TestDoubles;
using Happie.Shared.Contracts;
using Happie.Web.Components;
using Happie.Web.Http;
using Happie.Web.Resources;
using Happie.Web.Services;
using Happie.Web.Services.Caching;
using Happie.Web.Tests.Helpers;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Moq;
using RichardSzalay.MockHttp;
using MockHttp = RichardSzalay.MockHttp.MockHttpMessageHandler;

namespace Happie.Web.Tests.Components;

public class DishCompareModalTests : BunitContext
{
    private static readonly Guid SavedDishId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid FamilyId = Guid.Parse("22222222-2222-2222-2222-222222222222");

    private readonly Mock<IPublicDishApiClient> _publicDishApiMock = new();
    private readonly Mock<ICachedApiClient> _cachedApiMock = new();
    private readonly Mock<IConnectivityService> _connectivityMock = new();
    private readonly MockHttp _mockHttp = new();
    private readonly List<IngredientDto> _ownIngredients = [];

    public DishCompareModalTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        _connectivityMock.Setup(x => x.IsOnline).Returns(true);
        _cachedApiMock
            .Setup(x => x.GetSavedDishesAsync())
            .ReturnsAsync(new SavedDishesFetchResult([new SavedDishDto(SavedDishId, "Pizza")], false, false));

        var httpClient = _mockHttp.ToHttpClient();
        httpClient.BaseAddress = new Uri("http://localhost/api/");
        Services.AddSingleton(httpClient);
        Services.AddSingleton(_cachedApiMock.Object);
        Services.AddSingleton(_publicDishApiMock.Object);
        Services.AddSingleton(_connectivityMock.Object);
        Services.AddSingleton<IStringLocalizer<AppStrings>>(new EnglishStringLocalizer());

        SetupOwnRecipeRequests();
    }

    [Fact]
    public void TakeOver_SummaryDiffers_PutsSummaryToSummaryEndpoint()
    {
        // Arrange.
        var summaryRequest = _mockHttp
            .When(HttpMethod.Put, $"http://localhost/api/saved-dishes/{SavedDishId}/summary")
            .Respond(System.Net.HttpStatusCode.NoContent);
        SetupGetOwnVariants(CreateOtherGroup());
        var cut = RenderModal(CreateOtherGroup());
        cut.WaitForElement("button.dish-compare__take-over");

        // Act.
        cut.Find("button.dish-compare__take-over").Click();

        // Assert.
        cut.WaitForAssertion(() => Assert.Equal(1, _mockHttp.GetMatchCount(summaryRequest)));
    }

    [Fact]
    public void ReplaceMine_Clicked_AsksConfirmationBeforeCallingReplace()
    {
        // Arrange.
        SetupGetOwnVariants(CreateOtherGroup());
        var cut = RenderModal(CreateOtherGroup());
        cut.WaitForElement("button.dish-compare__take-over");

        // Act.
        cut.Find("button.modal-btn--primary").Click();

        // Assert.
        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll("button.modal-btn--danger")));
        _publicDishApiMock.Verify(x => x.ReplaceAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public void ReplaceMine_Confirmed_CallsReplaceWithFamilyAndContentHash()
    {
        // Arrange.
        var group = CreateOtherGroup();
        SetupGetOwnVariants(group);
        SetupReplace(new SavedDishDto(SavedDishId, "Pizza"));
        var cut = RenderModal(group);
        cut.WaitForElement("button.dish-compare__take-over");
        cut.Find("button.modal-btn--primary").Click();
        cut.WaitForElement("button.modal-btn--danger");

        // Act.
        cut.Find("button.modal-btn--danger").Click();

        // Assert.
        cut.WaitForAssertion(() => _publicDishApiMock.Verify(x => x.ReplaceAsync(SavedDishId, FamilyId, group.ContentHash), Times.Once));
    }

    [Fact]
    public void ReplaceMine_Cancelled_DoesNotCallReplace()
    {
        // Arrange.
        SetupGetOwnVariants(CreateOtherGroup());
        var cut = RenderModal(CreateOtherGroup());
        cut.WaitForElement("button.dish-compare__take-over");
        cut.Find("button.modal-btn--primary").Click();
        cut.WaitForElement("button.modal-btn--danger");

        // Act.
        cut.FindAll("button.modal-btn--cancel").Last().Click();

        // Assert.
        _publicDishApiMock.Verify(x => x.ReplaceAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public void Render_Loaded_ExplainsThatTheirVersionIsCopyInOtherHousehold()
    {
        // Arrange.
        SetupGetOwnVariants(CreateOtherGroup());

        // Act.
        var cut = RenderModal(CreateOtherGroup());

        // Assert.
        cut.WaitForAssertion(() => Assert.Equal(
            "Their version is a copy of the same dish in another household.",
            cut.Find(".dish-compare__intro").TextContent));
    }

    [Fact]
    public void Render_Loaded_ShowsNoTakeOverNote()
    {
        // Arrange.
        SetupGetOwnVariants(CreateOtherGroup());

        // Act.
        var cut = RenderModal(CreateOtherGroup());
        cut.WaitForElement("button.dish-compare__take-over");

        // Assert.
        Assert.Empty(cut.FindAll(".dish-compare__note"));
    }

    [Fact]
    public void Render_NoDifferences_HidesFooterAndShowsIdenticalMessage()
    {
        // Arrange.
        var group = CreateIdenticalGroup();
        SetupGetOwnVariants(group);

        // Act.
        var cut = RenderModal(group);

        // Assert.
        cut.WaitForAssertion(() => Assert.Equal(
            ("Our version is now the same as theirs.", 0, 0),
            (cut.Find(".dish-compare__identical").TextContent,
                cut.FindAll(".modal-shell__footer").Count,
                cut.FindAll(".dish-compare__footer-label, .modal-actions button").Count)));
    }

    [Fact]
    public void Render_Differences_ShowsFooter()
    {
        // Arrange.
        SetupGetOwnVariants(CreateOtherGroup());

        // Act.
        var cut = RenderModal(CreateOtherGroup());

        // Assert.
        cut.WaitForAssertion(() => Assert.Single(cut.FindAll(".modal-shell__footer")));
    }

    [Fact]
    public void Render_Loaded_LabelsFooterButtonsAsActingOnTheirWholeVersion()
    {
        // Arrange.
        SetupGetOwnVariants(CreateOtherGroup());

        // Act.
        var cut = RenderModal(CreateOtherGroup());

        // Assert.
        cut.WaitForAssertion(() => Assert.Equal(
            ("Or use their whole version:", "Save theirs as new dish", "Replace ours with theirs"),
            (cut.Find(".dish-compare__footer-label").TextContent,
                cut.Find("button.dish-compare__save-new").TextContent.Trim(),
                cut.Find("button.modal-btn--primary").TextContent.Trim())));
    }

    [Fact]
    public void TakeOver_Succeeded_ShowsSavedStatus()
    {
        // Arrange.
        _mockHttp
            .When(HttpMethod.Put, $"http://localhost/api/saved-dishes/{SavedDishId}/summary")
            .Respond(System.Net.HttpStatusCode.NoContent);
        SetupGetOwnVariants(CreateOtherGroup());
        var cut = RenderModal(CreateOtherGroup());
        cut.WaitForElement("button.dish-compare__take-over");

        // Act.
        cut.Find("button.dish-compare__take-over").Click();

        // Assert.
        cut.WaitForAssertion(() => Assert.Equal("Saved", cut.Find(".dish-compare__saved").TextContent));
    }

    [Fact]
    public void Render_Loaded_ShowsNoSavedStatusBeforeAnyTakeOver()
    {
        // Arrange.
        SetupGetOwnVariants(CreateOtherGroup());

        // Act.
        var cut = RenderModal(CreateOtherGroup());
        cut.WaitForElement("button.dish-compare__take-over");

        // Assert.
        Assert.Empty(cut.FindAll(".dish-compare__saved"));
    }

    [Fact]
    public void Render_IngredientMissingInTheirVersion_MarksItAndLabelsButtonRemove()
    {
        // Arrange.
        _ownIngredients.Add(new IngredientDto(Guid.NewGuid(), 1, Happie.Shared.Domain.UnitOfMeasurement.None, "Cheese", 0));
        SetupGetOwnVariants(CreateOtherGroup());

        // Act.
        var cut = RenderModal(CreateOtherGroup());

        // Assert.
        cut.WaitForAssertion(() =>
        {
            var button = cut.Find("button[aria-label='Remove this item from our version']");
            Assert.Equal("Remove", button.TextContent.Trim());
            Assert.Equal("Not in their version", cut.Find(".dish-compare__badge").TextContent);
        });
    }

    [Fact]
    public void Render_SummaryDiffers_LabelsButtonTakeOver()
    {
        // Arrange.
        SetupGetOwnVariants(CreateOtherGroup());

        // Act.
        var cut = RenderModal(CreateOtherGroup());

        // Assert.
        cut.WaitForAssertion(() => Assert.Equal(
            "Take over",
            cut.Find("button[aria-label='Take over this difference into our version']").TextContent.Trim()));
    }

    [Fact]
    public void Render_Loaded_FooterHasNoCloseButton()
    {
        // Arrange.
        SetupGetOwnVariants(CreateOtherGroup());

        // Act.
        var cut = RenderModal(CreateOtherGroup());

        // Assert.
        cut.WaitForAssertion(() => Assert.Equal(
            ["Save theirs as new dish", "Replace ours with theirs"],
            cut.FindAll(".modal-actions button").Select(x => x.TextContent.Trim()).ToList()));
    }

    [Fact]
    public void Render_EqualAndDifferingValues_MarksOnlyEqualCellsAsSame()
    {
        // Arrange.
        SetupGetOwnVariants(CreateOtherGroup());

        // Act.
        var cut = RenderModal(CreateOtherGroup());

        // Assert.
        cut.WaitForAssertion(() =>
        {
            var sections = cut.FindAll("section.dish-compare__section");
            Assert.Equal(2, sections[0].QuerySelectorAll(".dish-compare__cell--same").Length);
            Assert.Empty(sections[1].QuerySelectorAll(".dish-compare__cell--same"));
        });
    }

    [Fact]
    public void Render_Loaded_ShowsOursAndTheirsLegendAndBars()
    {
        // Arrange.
        SetupGetOwnVariants(CreateOtherGroup());

        // Act.
        var cut = RenderModal(CreateOtherGroup());

        // Assert.
        cut.WaitForAssertion(() => Assert.Equal(
            ["Ours", "Theirs"],
            cut.FindAll(".dish-compare__legend-item").Select(x => x.TextContent.Trim()).ToList()));
    }

    [Fact]
    public void SaveAsNew_Clicked_ShowsPrefilledPromptInsteadOfCompareDialog()
    {
        // Arrange.
        SetupGetOwnVariants(CreateOtherGroup());
        var cut = RenderModal(CreateOtherGroup());
        cut.WaitForElement("button.dish-compare__save-new:not([disabled])");

        // Act.
        cut.Find("button.dish-compare__save-new").Click();

        // Assert.
        cut.WaitForAssertion(() => Assert.Equal(
            ("Pizza", 0),
            (cut.Find("input.dish-compare__prompt-input").GetAttribute("value"), cut.FindAll(".dish-compare").Count)));
    }

    [Fact]
    public void SaveAsNew_Confirmed_CopiesWithEnteredDescriptionAndOpensNewDish()
    {
        // Arrange.
        var group = CreateOtherGroup();
        var newDishId = Guid.NewGuid();
        SetupGetOwnVariants(group);
        SetupCopy(PublicDishApiOutcome.Success, new SavedDishDto(newDishId, "Pizza 2"));
        var cut = RenderModal(group);
        cut.WaitForElement("button.dish-compare__save-new:not([disabled])");
        cut.Find("button.dish-compare__save-new").Click();
        cut.WaitForElement("input.dish-compare__prompt-input").Input("Pizza 2");

        // Act.
        cut.Find("button.dish-compare__prompt-confirm").Click();

        // Assert.
        cut.WaitForAssertion(() =>
        {
            _publicDishApiMock.Verify(x => x.CopyAsync(new CopyPublicDishRequest(FamilyId, group.ContentHash, "Pizza 2")), Times.Once);
            var navigationManager = (BunitNavigationManager)Services.GetRequiredService<NavigationManager>();
            Assert.Contains(navigationManager.History, x => x.Uri.EndsWith($"/saved-dishes/{newDishId}"));
        });
    }

    [Fact]
    public void SaveAsNew_DescriptionAlreadyExists_KeepsPromptOpenWithError()
    {
        // Arrange.
        SetupGetOwnVariants(CreateOtherGroup());
        SetupCopy(PublicDishApiOutcome.AlreadyExists, null);
        var cut = RenderModal(CreateOtherGroup());
        cut.WaitForElement("button.dish-compare__save-new:not([disabled])");
        cut.Find("button.dish-compare__save-new").Click();
        cut.WaitForElement("button.dish-compare__prompt-confirm");

        // Act.
        cut.Find("button.dish-compare__prompt-confirm").Click();

        // Assert.
        cut.WaitForAssertion(() => Assert.Equal(
            "You already have a dish with this name. Enter a different name.",
            cut.Find(".modal-shell__error").TextContent));
    }

    [Fact]
    public void SaveAsNew_VersionNoLongerAvailable_ReturnsToCompareDialogWithError()
    {
        // Arrange.
        SetupGetOwnVariants(CreateOtherGroup());
        SetupCopy(PublicDishApiOutcome.NotFound, null);
        var cut = RenderModal(CreateOtherGroup());
        cut.WaitForElement("button.dish-compare__save-new:not([disabled])");
        cut.Find("button.dish-compare__save-new").Click();
        cut.WaitForElement("button.dish-compare__prompt-confirm");

        // Act.
        cut.Find("button.dish-compare__prompt-confirm").Click();

        // Assert.
        cut.WaitForAssertion(() => Assert.Equal(
            ("This version is no longer available. The versions have been reloaded.", 1),
            (cut.Find(".modal-shell__error").TextContent, cut.FindAll(".dish-compare").Count)));
    }

    private IRenderedComponent<DishCompareModal> RenderModal(DishVariantGroupDto group)
    {
        return Render<DishCompareModal>(parameters => parameters
            .Add(x => x.SavedDishId, SavedDishId)
            .Add(x => x.FamilyId, FamilyId)
            .Add(x => x.Group, group)
            .Add(x => x.OnChanged, EventCallback.Factory.Create<bool>(this, _ => { }))
            .Add(x => x.OnClose, EventCallback.Factory.Create(this, () => { })));
    }

    private void SetupOwnRecipeRequests()
    {
        _mockHttp.When(HttpMethod.Get, $"http://localhost/api/saved-dishes/{SavedDishId}/summary")
            .Respond("application/json", JsonSerializer.Serialize(new RecipeSummaryResponse(null, null, null)));
        _mockHttp.When(HttpMethod.Get, $"http://localhost/api/saved-dishes/{SavedDishId}/ingredients")
            .Respond(_ => new HttpResponseMessage(System.Net.HttpStatusCode.OK)
            {
                Content = new StringContent(
                    JsonSerializer.Serialize(new IngredientsResponse(_ownIngredients, [])),
                    System.Text.Encoding.UTF8,
                    "application/json")
            });
        _mockHttp.When(HttpMethod.Get, $"http://localhost/api/saved-dishes/{SavedDishId}/instructions")
            .Respond("application/json", JsonSerializer.Serialize(new InstructionsResponse([])));
    }

    private void SetupGetOwnVariants(DishVariantGroupDto group)
    {
        _publicDishApiMock
            .Setup(x => x.GetOwnVariantsAsync(SavedDishId))
            .ReturnsAsync(new PublicDishApiResult<DishVariantsResponse>(
                PublicDishApiOutcome.Success,
                new DishVariantsResponse(FamilyId, true, [group])));
    }

    private void SetupReplace(SavedDishDto returns)
    {
        _publicDishApiMock
            .Setup(x => x.ReplaceAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<string>()))
            .ReturnsAsync(new PublicDishApiResult<SavedDishDto>(PublicDishApiOutcome.Success, returns));
    }

    private void SetupCopy(PublicDishApiOutcome outcome, SavedDishDto? returns)
    {
        _publicDishApiMock
            .Setup(x => x.CopyAsync(It.IsAny<CopyPublicDishRequest>()))
            .ReturnsAsync(new PublicDishApiResult<SavedDishDto>(outcome, returns));
    }

    private static DishVariantGroupDto CreateIdenticalGroup() =>
        PublicDishTestData.CreateGroup(
            new DishContentDto("Pizza", null, null, null, [], []),
            contentHash: "identical-hash");

    private static DishVariantGroupDto CreateOtherGroup() =>
        PublicDishTestData.CreateGroup(
            new DishContentDto("Pizza", "Crispy", null, null, [], []),
            contentHash: "other-hash");
}
