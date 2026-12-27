using Bunit;
using Happie.Shared.Contracts;
using Happie.Web.Components;
using Happie.Web.Resources;
using Happie.Web.Services;
using Happie.Web.Tests.Helpers;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Moq;

namespace Happie.Web.Tests.Components;

public class DishPreviewModalTests : BunitContext
{
    private readonly Mock<IConnectivityService> _connectivityMock = new();

    public DishPreviewModalTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        _connectivityMock.Setup(x => x.IsOnline).Returns(true);

        Services.AddSingleton(_connectivityMock.Object);
        Services.AddSingleton<IStringLocalizer<AppStrings>>(new EnglishStringLocalizer());
    }

    [Fact]
    public void Render_FullContent_ShowsEveryPart()
    {
        // Arrange.
        var group = PublicDishTestData.CreateGroup(PublicDishTestData.CreateFullContent(), householdCount: 4);

        // Act.
        var cut = RenderModal(group);

        // Assert.
        Assert.Equal(
            ["Summary", "Ingredients", "Instructions"],
            cut.FindAll(".dish-preview__heading").Select(x => x.TextContent).ToList());
        Assert.Contains("45 min", cut.Find(".dish-preview__fact-value").TextContent);
        Assert.Equal("Minced beef", cut.Find(".dish-preview__ingredient .dish-preview__name").TextContent);
        Assert.NotEmpty(cut.FindAll("ol.dish-preview__steps .dish-preview__step"));
    }

    [Fact]
    public void Render_DescriptionOnly_ShowsNoPartsAndNoContentMessage()
    {
        // Arrange.
        var group = PublicDishTestData.CreateGroup(PublicDishTestData.CreateContent("Toast"));

        // Act.
        var cut = RenderModal(group);

        // Assert.
        Assert.Empty(cut.FindAll(".dish-preview__heading, .dish-preview__facts"));
        Assert.Equal("This version has no recipe.", cut.Find(".dish-preview__empty").TextContent);
    }

    [Fact]
    public void Render_HasOwnVersion_ShowsHint()
    {
        // Arrange.
        var group = PublicDishTestData.CreateGroup(PublicDishTestData.CreateContent("Toast"));

        // Act.
        var cut = RenderModal(group, hasOwnVersion: true);

        // Assert.
        Assert.Equal("You already have a version of this dish.", cut.Find(".dish-preview__hint").TextContent);
    }

    [Fact]
    public void Render_NoOwnVersion_ShowsNoHint()
    {
        // Arrange.
        var group = PublicDishTestData.CreateGroup(PublicDishTestData.CreateContent("Toast"));

        // Act.
        var cut = RenderModal(group);

        // Assert.
        Assert.Empty(cut.FindAll(".dish-preview__hint"));
    }

    [Fact]
    public void Copy_ButtonClicked_InvokesCallbackWithGroup()
    {
        // Arrange.
        var group = PublicDishTestData.CreateGroup(PublicDishTestData.CreateContent("Toast"));
        DishVariantGroupDto? copied = null;
        var cut = RenderModal(group, onCopy: x => copied = x);

        // Act.
        cut.Find("button.modal-btn--primary").Click();

        // Assert.
        Assert.Equal(group, copied);
    }

    [Fact]
    public void Cancel_ButtonClicked_InvokesCancelCallback()
    {
        // Arrange.
        var group = PublicDishTestData.CreateGroup(PublicDishTestData.CreateContent("Toast"));
        var isCancelled = false;
        var cut = RenderModal(group, onCancel: () => isCancelled = true);

        // Act.
        cut.Find("button.modal-btn--cancel").Click();

        // Assert.
        Assert.True(isCancelled);
    }

    [Fact]
    public void Render_GroupNull_ShowsLoadingDotsAndDisablesCopy()
    {
        // Arrange.
        // No group yet.

        // Act.
        var cut = RenderModal(null);

        // Assert.
        Assert.Single(cut.FindComponents<LoadingDots>());
        Assert.True(cut.Find("button.modal-btn--primary").HasAttribute("disabled"));
    }

    private IRenderedComponent<DishPreviewModal> RenderModal(
        DishVariantGroupDto? group,
        bool hasOwnVersion = false,
        Action<DishVariantGroupDto>? onCopy = null,
        Action? onCancel = null)
    {
        return Render<DishPreviewModal>(parameters => parameters
            .Add(x => x.Group, group)
            .Add(x => x.HasOwnVersion, hasOwnVersion)
            .Add(x => x.OnCopy, EventCallback.Factory.Create<DishVariantGroupDto>(this, x => onCopy?.Invoke(x)))
            .Add(x => x.OnCancel, EventCallback.Factory.Create(this, () => onCancel?.Invoke())));
    }
}
