using Happie.Api.Results;
using Happie.Api.Services;
using Happie.Shared.Contracts;
using Happie.Shared.Domain;
using Xunit;

namespace Happie.Api.IntegrationTests.PublicDishes;

/// <summary>
/// Integration tests that run the real saved dish and recipe handlers with the real index updater against Azurite
/// and check the two index tables after every kind of change.
/// </summary>
public class PublicDishIndexMaintenanceIntegrationTests
{
    private readonly PublicDishTestServices _services = new();

    [Fact]
    public async Task SetPublicAsync_Publish_WritesVariantRowWithContentHash()
    {
        // Arrange.
        var householdId = Guid.NewGuid();

        // Act.
        var dish = await _services.CreatePublishedDishWithFamilyAsync(householdId, "Pasta");
        var variant = await _services.VariantRepository.GetAsync(dish.DishFamilyId!.Value, householdId, dish.Id);

        // Assert.
        var content = await _services.ContentLoader.LoadAsync(householdId, dish.Id);
        Assert.Equal(DishContentHasher.Compute(content!), variant!.ContentHash);
    }

    [Fact]
    public async Task SetPublicAsync_Publish_WritesFamilyRowWithOneHousehold()
    {
        // Arrange.
        var householdId = Guid.NewGuid();

        // Act.
        var dish = await _services.CreatePublishedDishWithFamilyAsync(householdId, "Pasta");
        var families = await _services.FamilyRepository.GetAllAsync();

        // Assert.
        var family = Assert.Single(families);
        Assert.Equal((dish.DishFamilyId!.Value, "Pasta", 1), (family.FamilyId, family.Description, family.HouseholdCount));
    }

    [Fact]
    public async Task DuplicateAsync_NotPublished_WritesNoIndexRows()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var created = await _services.SavedDishHandler.CreateAsync(householdId, "Pasta");

        // Act.
        var duplicate = await _services.SavedDishHandler.DuplicateAsync(householdId, created.SavedDish!.Id, "Pasta kopie");
        var families = await _services.FamilyRepository.GetAllAsync();

        // Assert.
        Assert.Empty(families);
        Assert.Equal(SavedDishDuplicateOutcome.Created, duplicate.Outcome);
    }

    [Fact]
    public async Task SetPublicAsync_Unpublish_RemovesVariantAndFamilyRows()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var dish = await _services.CreatePublishedDishWithFamilyAsync(householdId, "Pasta");

        // Act.
        await _services.SavedDishHandler.SetPublicAsync(householdId, dish.Id, false);
        var variants = await _services.VariantRepository.GetByFamilyAsync(dish.DishFamilyId!.Value);
        var families = await _services.FamilyRepository.GetAllAsync();

        // Assert.
        Assert.Empty(variants);
        Assert.Empty(families);
    }

    [Fact]
    public async Task UpdateAsync_Rename_UpdatesDescriptionAndHashInBothIndexTables()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var dish = await _services.CreatePublishedDishWithFamilyAsync(householdId, "Pasta");
        var before = await _services.VariantRepository.GetAsync(dish.DishFamilyId!.Value, householdId, dish.Id);

        // Act.
        await _services.SavedDishHandler.UpdateAsync(householdId, dish.Id, "Pasta pesto");
        var after = await _services.VariantRepository.GetAsync(dish.DishFamilyId.Value, householdId, dish.Id);
        var families = await _services.FamilyRepository.GetAllAsync();

        // Assert.
        Assert.Equal(("Pasta pesto", true, "Pasta pesto"), (after!.Description, after.ContentHash != before!.ContentHash, Assert.Single(families).Description));
    }

    [Fact]
    public async Task UpdateSummaryAsync_ChangedSummary_UpdatesVariantHash()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var dish = await _services.CreatePublishedDishWithFamilyAsync(householdId, "Pasta");
        var before = await _services.VariantRepository.GetAsync(dish.DishFamilyId!.Value, householdId, dish.Id);

        // Act.
        await _services.RecipeHandler.UpdateSummaryAsync(householdId, dish.Id, new UpdateSummaryRequest("Een nieuwe samenvatting", 30, 4), CancellationToken.None);
        var after = await _services.VariantRepository.GetAsync(dish.DishFamilyId.Value, householdId, dish.Id);

        // Assert.
        var content = await _services.ContentLoader.LoadAsync(householdId, dish.Id);
        Assert.Equal((DishContentHasher.Compute(content!), true), (after!.ContentHash, after.ContentHash != before!.ContentHash));
    }

    [Fact]
    public async Task UpdateIngredientsAsync_AddedIngredient_UpdatesVariantHash()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var dish = await _services.CreatePublishedDishWithFamilyAsync(householdId, "Pasta");
        var before = await _services.VariantRepository.GetAsync(dish.DishFamilyId!.Value, householdId, dish.Id);
        var request = new UpdateIngredientsRequest(
        [
            new IngredientDto(Guid.NewGuid(), 500, UnitOfMeasurement.G, "Pasta", 0),
            new IngredientDto(Guid.NewGuid(), 2, UnitOfMeasurement.Clove, "Knoflook", 1),
            new IngredientDto(Guid.NewGuid(), 1, UnitOfMeasurement.Bunch, "Basilicum", 2),
        ]);

        // Act.
        await _services.RecipeHandler.UpdateIngredientsAsync(householdId, dish.Id, request, CancellationToken.None);
        var after = await _services.VariantRepository.GetAsync(dish.DishFamilyId.Value, householdId, dish.Id);

        // Assert.
        var content = await _services.ContentLoader.LoadAsync(householdId, dish.Id);
        Assert.Equal((DishContentHasher.Compute(content!), true), (after!.ContentHash, after.ContentHash != before!.ContentHash));
    }

    [Fact]
    public async Task UpdateInstructionsAsync_ChangedInstruction_UpdatesVariantHash()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var dish = await _services.CreatePublishedDishWithFamilyAsync(householdId, "Pasta");
        var before = await _services.VariantRepository.GetAsync(dish.DishFamilyId!.Value, householdId, dish.Id);
        var request = new UpdateInstructionsRequest([new CookingInstructionDto(Guid.NewGuid(), "Alles samen koken.", 0)]);

        // Act.
        await _services.RecipeHandler.UpdateInstructionsAsync(householdId, dish.Id, request, CancellationToken.None);
        var after = await _services.VariantRepository.GetAsync(dish.DishFamilyId.Value, householdId, dish.Id);

        // Assert.
        var content = await _services.ContentLoader.LoadAsync(householdId, dish.Id);
        Assert.Equal((DishContentHasher.Compute(content!), true), (after!.ContentHash, after.ContentHash != before!.ContentHash));
    }

    [Fact]
    public async Task UpdateSummaryAsync_UnchangedSummary_KeepsChangedAt()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var dish = await _services.CreatePublishedDishWithFamilyAsync(householdId, "Pasta");
        var before = await _services.VariantRepository.GetAsync(dish.DishFamilyId!.Value, householdId, dish.Id);

        // Act.
        await _services.RecipeHandler.UpdateSummaryAsync(householdId, dish.Id, new UpdateSummaryRequest("Lekker en snel", 30, 4), CancellationToken.None);
        var after = await _services.VariantRepository.GetAsync(dish.DishFamilyId.Value, householdId, dish.Id);

        // Assert.
        Assert.Equal(before!.ChangedAt, after!.ChangedAt);
    }

    [Fact]
    public async Task DeleteAsync_PublishedDish_RemovesVariantAndFamilyRows()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var dish = await _services.CreatePublishedDishWithFamilyAsync(householdId, "Pasta");

        // Act.
        var result = await _services.SavedDishHandler.DeleteAsync(householdId, dish.Id);
        var variants = await _services.VariantRepository.GetByFamilyAsync(dish.DishFamilyId!.Value);
        var families = await _services.FamilyRepository.GetAllAsync();

        // Assert.
        Assert.Equal((SavedDishDeleteResult.Deleted, 0, 0), (result, variants.Count, families.Count));
    }

    [Fact]
    public async Task CopyAsync_SecondHousehold_CountsBothHouseholdsInFamilyRow()
    {
        // Arrange.
        var ownerId = Guid.NewGuid();
        var copierId = Guid.NewGuid();
        var dish = await _services.CreatePublishedDishWithFamilyAsync(ownerId, "Pasta");
        var familyId = dish.DishFamilyId!.Value;
        var variant = await _services.VariantRepository.GetAsync(familyId, ownerId, dish.Id);

        // Act.
        var copy = await _services.PublicDishHandler.CopyAsync(copierId, familyId, variant!.ContentHash, null);
        var families = await _services.FamilyRepository.GetAllAsync();

        // Assert.
        Assert.Equal((PublicDishCopyOutcome.Created, 2), (copy.Outcome, Assert.Single(families).HouseholdCount));
    }

    [Fact]
    public async Task DeleteAsync_OneOfTwoHouseholds_KeepsFamilyWithOtherHousehold()
    {
        // Arrange.
        var ownerId = Guid.NewGuid();
        var copierId = Guid.NewGuid();
        var dish = await _services.CreatePublishedDishWithFamilyAsync(ownerId, "Pasta");
        var familyId = dish.DishFamilyId!.Value;
        var variant = await _services.VariantRepository.GetAsync(familyId, ownerId, dish.Id);
        var copy = await _services.PublicDishHandler.CopyAsync(copierId, familyId, variant!.ContentHash, null);

        // Act.
        await _services.SavedDishHandler.DeleteAsync(copierId, copy.SavedDish!.Id);
        var rows = await _services.VariantRepository.GetByFamilyAsync(familyId);
        var families = await _services.FamilyRepository.GetAllAsync();

        // Assert.
        Assert.Equal((ownerId, 1), (Assert.Single(rows).HouseholdId, Assert.Single(families).HouseholdCount));
    }
}
