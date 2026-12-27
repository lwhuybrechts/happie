using Bunit;
using Happie.Shared.Contracts;
using Happie.Web.Components;
using Happie.Web.Domain;
using Happie.Web.Resources;
using Happie.Web.Services;
using Happie.Web.Tests.Helpers;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Moq;

namespace Happie.Web.Tests.Components;

public class DishVariantPickerTests : BunitContext
{
    private readonly Mock<IConnectivityService> _connectivityMock = new();

    public DishVariantPickerTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        _connectivityMock.Setup(x => x.IsOnline).Returns(true);

        Services.AddSingleton(_connectivityMock.Object);
        Services.AddSingleton<IStringLocalizer<AppStrings>>(new EnglishStringLocalizer());
    }

    [Fact]
    public void Render_TwoGroups_ShowsOneCardPerGroupWithVersionLetters()
    {
        // Arrange.
        var groups = CreateTwoGroups();

        // Act.
        var cut = RenderPicker(groups);

        // Assert.
        Assert.Equal(
            ["Version A", "Version B"],
            cut.FindAll(".dish-variant-picker__version").Select(x => x.TextContent).ToList());
    }

    [Fact]
    public void Render_MostUsedGroup_ShowsBadgeOnlyOnThatCard()
    {
        // Arrange.
        var groups = CreateTwoGroups();

        // Act.
        var cut = RenderPicker(groups);

        // Assert.
        var badgeCardTexts = cut.FindAll(".dish-variant-picker__card")
            .Select(x => x.QuerySelector(".dish-variant-picker__badge")?.TextContent)
            .ToList();
        Assert.Equal(["Most used", null], badgeCardTexts);
    }

    [Fact]
    public void Render_Groups_ShowsHouseholdCountPerCard()
    {
        // Arrange.
        var groups = CreateTwoGroups();

        // Act.
        var cut = RenderPicker(groups);

        // Assert.
        Assert.Equal(
            ["Used by 5 households", "Used by 1 household"],
            cut.FindAll(".dish-variant-picker__meta").Select(x => x.TextContent.Split('·')[0].Trim()).ToList());
    }

    [Fact]
    public void Render_Groups_PreselectsFirstCard()
    {
        // Arrange.
        var groups = CreateTwoGroups();

        // Act.
        var cut = RenderPicker(groups);

        // Assert.
        Assert.Equal(
            ["true", "false"],
            cut.FindAll(".dish-variant-picker__card").Select(x => x.GetAttribute("aria-checked")).ToList());
    }

    [Fact]
    public void Render_Groups_ShowsNoGuidInMarkup()
    {
        // Arrange.
        var groups = CreateTwoGroups();

        // Act.
        var cut = RenderPicker(groups);

        // Assert.
        Assert.DoesNotMatch("[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}", cut.Markup);
    }

    [Fact]
    public void Render_SecondCardWithOtherWords_HighlightsDifferencesAgainstFirstCard()
    {
        // Arrange.
        var groups = CreateTwoGroups();

        // Act.
        var cut = RenderPicker(groups);

        // Assert.
        var marks = cut.FindAll(".dish-variant-picker__card")[1].QuerySelectorAll("mark").Select(x => x.TextContent).ToList();
        Assert.Equal(["Spicy"], marks);
    }

    [Fact]
    public void Render_HasOwnVersionInCopyMode_ShowsHint()
    {
        // Arrange.
        var groups = CreateTwoGroups();

        // Act.
        var cut = RenderPicker(groups, hasOwnVersion: true);

        // Assert.
        Assert.Equal("You already have a version of this dish.", cut.Find(".dish-variant-picker__hint").TextContent);
    }

    [Fact]
    public void Confirm_SecondCardSelected_PassesSecondGroup()
    {
        // Arrange.
        var groups = CreateTwoGroups();
        DishVariantGroupDto? confirmed = null;
        var cut = RenderPicker(groups, onConfirm: group => confirmed = group);
        cut.FindAll(".dish-variant-picker__card")[1].Click();

        // Act.
        cut.Find("button.modal-btn--primary").Click();

        // Assert.
        Assert.Equal(groups[1], confirmed);
    }

    private IRenderedComponent<DishVariantPicker> RenderPicker(
        IReadOnlyList<DishVariantGroupDto> groups,
        bool hasOwnVersion = false,
        Action<DishVariantGroupDto>? onConfirm = null)
    {
        return Render<DishVariantPicker>(parameters => parameters
            .Add(x => x.Groups, groups)
            .Add(x => x.Mode, DishVariantPickerMode.Copy)
            .Add(x => x.HasOwnVersion, hasOwnVersion)
            .Add(x => x.OnConfirm, EventCallback.Factory.Create<DishVariantGroupDto>(this, group => onConfirm?.Invoke(group)))
            .Add(x => x.OnClose, EventCallback.Factory.Create(this, () => { })));
    }

    private static List<DishVariantGroupDto> CreateTwoGroups() =>
    [
        PublicDishTestData.CreateGroup(PublicDishTestData.CreateContent("Tomato soup"), versionIndex: 0, householdCount: 5, isMostUsed: true),
        PublicDishTestData.CreateGroup(PublicDishTestData.CreateContent("Spicy Tomato soup"), versionIndex: 1, householdCount: 1),
    ];
}
