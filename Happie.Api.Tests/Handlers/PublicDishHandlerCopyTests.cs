using ExpectedObjects;
using Happie.Api.Domain;
using Happie.Api.Results;
using Happie.Api.Tests.Fakes;

namespace Happie.Api.Tests.Handlers;

/// <summary>Edge case and example tests for <see cref="Happie.Api.Handlers.PublicDishHandler.CopyAsync"/>.</summary>
public class PublicDishHandlerCopyTests
{
    private readonly PublicDishTestStack _stack = new();

    [Fact]
    public async Task CopyAsync_OwnVariant_ReturnsNotFound()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var familyId = Guid.NewGuid();
        var own = await _stack.SeedDishAsync(householdId, familyId, "Curry");
        var contentHash = await _stack.GetContentHashAsync(own);

        // Act.
        var result = await _stack.PublicDishHandler.CopyAsync(householdId, familyId, contentHash, null);

        // Assert.
        Assert.Equal(PublicDishCopyOutcome.NotFound, result.Outcome);
    }

    [Fact]
    public async Task CopyAsync_HiddenVariant_ReturnsNotFound()
    {
        // Arrange.
        var familyId = Guid.NewGuid();
        var hidden = await _stack.SeedDishAsync(Guid.NewGuid(), familyId, "Curry", isPublic: false);
        var contentHash = await _stack.GetContentHashAsync(hidden);

        // Act.
        var result = await _stack.PublicDishHandler.CopyAsync(Guid.NewGuid(), familyId, contentHash, null);

        // Assert.
        Assert.Equal(PublicDishCopyOutcome.NotFound, result.Outcome);
    }

    [Fact]
    public async Task CopyAsync_VariantUnpublishedAfterIndexing_ReturnsNotFound()
    {
        // Arrange.
        var familyId = Guid.NewGuid();
        var source = await _stack.SeedDishAsync(Guid.NewGuid(), familyId, "Curry");
        var contentHash = await _stack.GetContentHashAsync(source);
        await _stack.SavedDishRepository.UpsertAsync(source with { IsPublic = false });

        // Act.
        var result = await _stack.PublicDishHandler.CopyAsync(Guid.NewGuid(), familyId, contentHash, null);

        // Assert.
        Assert.Equal(PublicDishCopyOutcome.NotFound, result.Outcome);
    }

    [Fact]
    public async Task CopyAsync_UnknownContentHash_ReturnsNotFound()
    {
        // Arrange.
        var familyId = Guid.NewGuid();
        await _stack.SeedDishAsync(Guid.NewGuid(), familyId, "Curry");

        // Act.
        var result = await _stack.PublicDishHandler.CopyAsync(Guid.NewGuid(), familyId, "unknown-hash", null);

        // Assert.
        Assert.Equal(PublicDishCopyOutcome.NotFound, result.Outcome);
    }

    [Fact]
    public async Task CopyAsync_OwnerChangedContentAfterIndexing_ReturnsNotFound()
    {
        // Arrange.
        var ownerId = Guid.NewGuid();
        var familyId = Guid.NewGuid();
        var source = await _stack.SeedDishAsync(ownerId, familyId, "Curry");
        var contentHash = await _stack.GetContentHashAsync(source);
        await _stack.RecipeSummaryRepository.UpsertAsync(new RecipeSummary(ownerId, source.Id, "Changed summary", 30, 4));

        // Act.
        var result = await _stack.PublicDishHandler.CopyAsync(Guid.NewGuid(), familyId, contentHash, null);

        // Assert.
        Assert.Equal(PublicDishCopyOutcome.NotFound, result.Outcome);
    }

    [Fact]
    public async Task CopyAsync_VisibleVariant_CreatesPublicCopyWithProvenanceAndFamily()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var familyId = Guid.NewGuid();
        var source = await _stack.SeedDishAsync(Guid.NewGuid(), familyId, "Curry");
        var contentHash = await _stack.GetContentHashAsync(source);

        // Act.
        var result = await _stack.PublicDishHandler.CopyAsync(householdId, familyId, contentHash, null);

        // Assert.
        var copy = result.SavedDish!;
        new SavedDish(
                copy.Id,
                householdId,
                "Curry",
                false,
                HasContent: true,
                IsPublic: true,
                DishFamilyId: familyId,
                CopiedFromDishId: source.Id,
                DishFamilyJoinedAt: copy.DishFamilyJoinedAt)
            .ToExpectedObject()
            .ShouldEqual(copy);
    }

    [Fact]
    public async Task CopyAsync_SourceWithCheckedIngredient_CopiesNoIngredientChecks()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var familyId = Guid.NewGuid();
        var source = await _stack.SeedDishAsync(Guid.NewGuid(), familyId, "Curry");
        var contentHash = await _stack.GetContentHashAsync(source);

        // Act.
        var result = await _stack.PublicDishHandler.CopyAsync(householdId, familyId, contentHash, null);

        // Assert.
        var checks = await _stack.IngredientCheckRepository.GetAllAsync(householdId, result.SavedDish!.Id);
        Assert.Empty(checks);
    }

    [Fact]
    public async Task CopyAsync_VisibleVariant_LeavesSourceUnchanged()
    {
        // Arrange.
        var ownerId = Guid.NewGuid();
        var familyId = Guid.NewGuid();
        var source = await _stack.SeedDishAsync(ownerId, familyId, "Curry");
        var contentHash = await _stack.GetContentHashAsync(source);

        // Act.
        await _stack.PublicDishHandler.CopyAsync(Guid.NewGuid(), familyId, contentHash, null);

        // Assert.
        var stored = await _stack.SavedDishRepository.GetAsync(ownerId, source.Id);
        source.ToExpectedObject().ShouldEqual(stored);
    }
}
