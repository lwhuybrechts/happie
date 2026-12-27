using Happie.Api.Domain;
using Happie.Api.Services;
using Happie.Shared.Contracts;
using Xunit;

namespace Happie.Api.IntegrationTests.PublicDishes;

/// <summary>Integration tests for loading dish content from the owning household's partitions against Azurite.</summary>
public class PublicDishContentLoadingIntegrationTests
{
    private readonly PublicDishTestServices _services = new();

    [Fact]
    public async Task LoadAsync_DishWithRecipe_ReturnsOrderedContentWithoutIdentifiers()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var dish = await _services.CreatePublishedDishWithFamilyAsync(householdId, "Pasta");

        // Act.
        var result = await _services.ContentLoader.LoadAsync(householdId, dish.Id);

        // Assert.
        AssertPastaContent(result);
    }

    [Fact]
    public async Task LoadAsync_DishOfOtherHousehold_ReturnsNull()
    {
        // Arrange.
        var ownerId = Guid.NewGuid();
        var dish = await _services.CreatePublishedDishWithFamilyAsync(ownerId, "Pasta");

        // Act.
        var result = await _services.ContentLoader.LoadAsync(Guid.NewGuid(), dish.Id);

        // Assert.
        Assert.Null(result);
    }

    [Fact]
    public async Task LoadAsync_DishWithoutRecipe_ReturnsEmptyRecipeContent()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var created = await _services.SavedDishHandler.CreateAsync(householdId, "Soep");

        // Act.
        var result = await _services.ContentLoader.LoadAsync(householdId, created.SavedDish!.Id);

        // Assert.
        Assert.Equal(("Soep", null, 0, 0), (result!.Description, result.Summary, result.Ingredients.Count, result.Instructions.Count));
    }

    [Fact]
    public async Task GetVariantsAsync_OtherHouseholdPublished_ReturnsContentOfOwningHousehold()
    {
        // Arrange.
        var ownerId = Guid.NewGuid();
        var viewerId = Guid.NewGuid();
        var dish = await _services.CreatePublishedDishWithFamilyAsync(ownerId, "Pasta");

        // Act.
        var result = await _services.PublicDishHandler.GetVariantsAsync(viewerId, dish.DishFamilyId!.Value);

        // Assert.
        var entry = Assert.Single(result!.Groups);
        AssertPastaContent(entry.Content);
    }

    [Fact]
    public async Task GetVariantsAsync_OtherHouseholdPublished_ReturnsGroupWithHashOfOwnerContent()
    {
        // Arrange.
        var ownerId = Guid.NewGuid();
        var dish = await _services.CreatePublishedDishWithFamilyAsync(ownerId, "Pasta");
        var ownerContent = await _services.ContentLoader.LoadAsync(ownerId, dish.Id);

        // Act.
        var result = await _services.PublicDishHandler.GetVariantsAsync(Guid.NewGuid(), dish.DishFamilyId!.Value);

        // Assert.
        var entry = Assert.Single(result!.Groups);
        Assert.Equal((DishContentHasher.Compute(ownerContent!), 1, false), (entry.Group.ContentHash, entry.Group.HouseholdCount, result.HasOwnVersion));
    }

    [Fact]
    public async Task GetVariantsAsync_OwnerRequests_ReturnsNull()
    {
        // Arrange.
        var ownerId = Guid.NewGuid();
        var dish = await _services.CreatePublishedDishWithFamilyAsync(ownerId, "Pasta");

        // Act.
        var result = await _services.PublicDishHandler.GetVariantsAsync(ownerId, dish.DishFamilyId!.Value);

        // Assert.
        Assert.Null(result);
    }

    [Fact]
    public async Task GetVariantsAsync_OwnerEditsRecipe_ReturnsUpdatedContentToOtherHousehold()
    {
        // Arrange.
        var ownerId = Guid.NewGuid();
        var dish = await _services.CreatePublishedDishWithFamilyAsync(ownerId, "Pasta");
        var request = new UpdateInstructionsRequest([new CookingInstructionDto(Guid.NewGuid(), "Alles samen koken.", 0)]);

        // Act.
        await _services.RecipeHandler.UpdateInstructionsAsync(ownerId, dish.Id, request, CancellationToken.None);
        var result = await _services.PublicDishHandler.GetVariantsAsync(Guid.NewGuid(), dish.DishFamilyId!.Value);

        // Assert.
        var entry = Assert.Single(result!.Groups);
        Assert.Equal(["Alles samen koken."], entry.Content.Instructions);
    }

    [Fact]
    public async Task GetVariantsAsync_OwnerUnpublishes_ReturnsNull()
    {
        // Arrange.
        var ownerId = Guid.NewGuid();
        var dish = await _services.CreatePublishedDishWithFamilyAsync(ownerId, "Pasta");
        await _services.SavedDishHandler.SetPublicAsync(ownerId, dish.Id, false);

        // Act.
        var result = await _services.PublicDishHandler.GetVariantsAsync(Guid.NewGuid(), dish.DishFamilyId!.Value);

        // Assert.
        Assert.Null(result);
    }

    private static void AssertPastaContent(DishContent? content)
    {
        Assert.Equal(
            (
                "Pasta",
                "Lekker en snel",
                (int?)30,
                (int?)4,
                "500 G Pasta|2 Clove Knoflook",
                "Kook de pasta.|Bak de knoflook."
            ),
            (
                content!.Description,
                content.Summary,
                content.CookingDurationMinutes,
                content.Servings,
                string.Join("|", content.Ingredients.Select(x => $"{x.Amount} {x.Unit} {x.Name}")),
                string.Join("|", content.Instructions)
            ));
    }
}
