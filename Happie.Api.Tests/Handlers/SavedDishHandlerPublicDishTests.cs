using ExpectedObjects;
using Happie.Api.Domain;
using Happie.Api.Results;
using Happie.Api.Tests.Fakes;

namespace Happie.Api.Tests.Handlers;

/// <summary>Edge case and example tests for publishing and duplicating saved dishes.</summary>
public class SavedDishHandlerPublicDishTests
{
    private readonly PublicDishTestStack _stack = new();

    [Fact]
    public async Task SetPublicAsync_UnknownDish_ReturnsNotFound()
    {
        // Arrange.
        var householdId = Guid.NewGuid();

        // Act.
        var result = await _stack.SavedDishHandler.SetPublicAsync(householdId, Guid.NewGuid(), true);

        // Assert.
        Assert.Equal(SavedDishPublishOutcome.NotFound, result.Outcome);
    }

    [Fact]
    public async Task SetPublicAsync_DishOfAnotherHousehold_ReturnsNotFound()
    {
        // Arrange.
        var dish = await _stack.SeedDishAsync(Guid.NewGuid(), Guid.NewGuid(), "Curry");

        // Act.
        var result = await _stack.SavedDishHandler.SetPublicAsync(Guid.NewGuid(), dish.Id, true);

        // Assert.
        Assert.Equal(SavedDishPublishOutcome.NotFound, result.Outcome);
    }

    [Fact]
    public async Task SetPublicAsync_PublishDeletedDish_ReturnsValidationErrorWithoutChange()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var dish = await _stack.SeedDishAsync(householdId, Guid.NewGuid(), "Curry", isPublic: false, isDeleted: true);

        // Act.
        var result = await _stack.SavedDishHandler.SetPublicAsync(householdId, dish.Id, true);

        // Assert.
        var stored = await _stack.SavedDishRepository.GetAsync(householdId, dish.Id);
        dish.ToExpectedObject().ShouldEqual(stored);
        Assert.Equal(SavedDishPublishOutcome.ValidationError, result.Outcome);
    }

    [Fact]
    public async Task SetPublicAsync_UnpublishDeletedDish_ClearsTheFlag()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var dish = await _stack.SeedDishAsync(householdId, Guid.NewGuid(), "Curry", isPublic: true, isDeleted: true);

        // Act.
        var result = await _stack.SavedDishHandler.SetPublicAsync(householdId, dish.Id, false);

        // Assert.
        Assert.False(result.SavedDish!.IsPublic);
    }

    [Fact]
    public async Task SetPublicAsync_PublishDishWithoutFamily_AssignsFamily()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var created = await _stack.SavedDishHandler.CreateAsync(householdId, "Curry");

        // Act.
        var result = await _stack.SavedDishHandler.SetPublicAsync(householdId, created.SavedDish!.Id, true);

        // Assert.
        Assert.True(result.SavedDish!.DishFamilyId is not null && result.SavedDish.DishFamilyJoinedAt is not null);
    }

    [Fact]
    public async Task SetPublicAsync_UnpublishDishWithoutFamily_KeepsNoFamily()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var created = await _stack.SavedDishHandler.CreateAsync(householdId, "Curry");

        // Act.
        var result = await _stack.SavedDishHandler.SetPublicAsync(householdId, created.SavedDish!.Id, false);

        // Assert.
        Assert.Null(result.SavedDish!.DishFamilyId);
    }

    [Fact]
    public async Task SetPublicAsync_PublishDishWithFamily_KeepsFamily()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var familyId = Guid.NewGuid();
        var dish = await _stack.SeedDishAsync(householdId, familyId, "Curry", isPublic: false);

        // Act.
        var result = await _stack.SavedDishHandler.SetPublicAsync(householdId, dish.Id, true);

        // Assert.
        Assert.Equal(familyId, result.SavedDish!.DishFamilyId);
    }

    [Fact]
    public async Task DuplicateAsync_UnknownSource_ReturnsNotFound()
    {
        // Arrange.
        var householdId = Guid.NewGuid();

        // Act.
        var result = await _stack.SavedDishHandler.DuplicateAsync(householdId, Guid.NewGuid(), "Curry two");

        // Assert.
        Assert.Equal(SavedDishDuplicateOutcome.NotFound, result.Outcome);
    }

    [Fact]
    public async Task DuplicateAsync_DeletedSource_ReturnsNotFound()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var dish = await _stack.SeedDishAsync(householdId, Guid.NewGuid(), "Curry", isPublic: false, isDeleted: true);

        // Act.
        var result = await _stack.SavedDishHandler.DuplicateAsync(householdId, dish.Id, "Curry two");

        // Assert.
        Assert.Equal(SavedDishDuplicateOutcome.NotFound, result.Outcome);
    }

    [Fact]
    public async Task DuplicateAsync_PublicSource_CreatesPrivateDuplicateInTheSameFamily()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var familyId = Guid.NewGuid();
        var source = await _stack.SeedDishAsync(householdId, familyId, "Curry", isPublic: true);

        // Act.
        var result = await _stack.SavedDishHandler.DuplicateAsync(householdId, source.Id, "Curry two");

        // Assert.
        var duplicate = result.SavedDish!;
        new SavedDish(
                duplicate.Id,
                householdId,
                "Curry two",
                false,
                HasContent: true,
                IsPublic: false,
                DishFamilyId: familyId,
                CopiedFromDishId: source.Id,
                DishFamilyJoinedAt: duplicate.DishFamilyJoinedAt)
            .ToExpectedObject()
            .ShouldEqual(duplicate);
    }

    [Fact]
    public async Task DuplicateAsync_PrivateDuplicate_IsNotIndexed()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var source = await _stack.SeedDishAsync(householdId, Guid.NewGuid(), "Curry", isPublic: true);

        // Act.
        var result = await _stack.SavedDishHandler.DuplicateAsync(householdId, source.Id, "Curry two");

        // Assert.
        Assert.DoesNotContain(_stack.VariantRepository.All, x => x.SavedDishId == result.SavedDish!.Id);
    }

    [Fact]
    public async Task ReplaceContentAsync_DescriptionConflict_ReturnsAlreadyExistsAndWritesNothing()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var familyId = Guid.NewGuid();
        var source = await _stack.SeedDishAsync(Guid.NewGuid(), familyId, "Stew");
        var target = await _stack.SeedDishAsync(householdId, familyId, "Soup", isPublic: false);
        await _stack.SeedDishAsync(householdId, Guid.NewGuid(), "stew", isPublic: false, isDeleted: true);
        var contentHash = await _stack.GetContentHashAsync(source);
        var before = Snapshot(householdId);

        // Act.
        var result = await _stack.SavedDishHandler.ReplaceContentAsync(householdId, target.Id, familyId, contentHash);

        // Assert.
        Assert.Equal(SavedDishReplaceOutcome.AlreadyExists, result.Outcome);
        Assert.Equal(before, Snapshot(householdId));
    }

    [Fact]
    public async Task ReplaceContentAsync_NoConflict_ReplacesTheDescription()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var familyId = Guid.NewGuid();
        var source = await _stack.SeedDishAsync(Guid.NewGuid(), familyId, "Stew");
        var target = await _stack.SeedDishAsync(householdId, familyId, "Soup", isPublic: false);
        var contentHash = await _stack.GetContentHashAsync(source);

        // Act.
        var result = await _stack.SavedDishHandler.ReplaceContentAsync(householdId, target.Id, familyId, contentHash);

        // Assert.
        Assert.Equal("Stew", result.SavedDish!.Description);
    }

    // Captures every row of the household that a replace can write, as text.
    private string Snapshot(Guid householdId)
    {
        var dishes = _stack.SavedDishRepository.All
            .Where(x => x.HouseholdId == householdId)
            .OrderBy(x => x.Id)
            .Select(x => x.ToString());
        var summaries = _stack.RecipeSummaryRepository.GetAllByHouseholdAsync(householdId).GetAwaiter().GetResult()
            .Select(x => x.ToString());
        var ingredients = _stack.IngredientRepository.GetAllByHouseholdAsync(householdId).GetAwaiter().GetResult()
            .Select(x => x.ToString());
        var instructions = _stack.CookingInstructionRepository.GetAllByHouseholdAsync(householdId).GetAwaiter().GetResult()
            .Select(x => x.ToString());
        var variants = _stack.VariantRepository.All
            .OrderBy(x => x.SavedDishId)
            .Select(x => x.ToString());
        var families = _stack.FamilyRepository.GetAllAsync().GetAwaiter().GetResult()
            .OrderBy(x => x.FamilyId)
            .Select(x => x.ToString());

        return string.Join("|", dishes.Concat(summaries).Concat(ingredients).Concat(instructions).Concat(variants).Concat(families));
    }
}
