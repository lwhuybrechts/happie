using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;
using Happie.Api.Domain;
using Happie.Api.Handlers;
using Happie.Api.Services;
using Happie.Api.Tests.Fakes;
using Happie.Shared.Contracts;
using Happie.Shared.Domain;
using Microsoft.Extensions.Logging.Abstractions;

namespace Happie.Api.Tests.Handlers;

/// <summary>
/// Property tests that run random operation sequences through the real handlers across several households
/// and compare the index tables with a rebuild from the source tables.
/// </summary>
public class PublicDishIndexRebuildPropertyTests
{
    private const int HouseholdCount = 3;

    private const int OperationKindCount = 13;

    private static readonly string[] Words = { "rice", "beans", "soup", "curry", "pasta", "salad" };

    // Feature: public-dishes, Property 3: Index equals a rebuild from the source
    /// <summary>
    /// For any sequence of operations across several households, the index tables equal the tables rebuilt from the
    /// source data, and refreshing every dish a second time changes nothing.
    /// Validates: Requirements 1.6, 3.1, 9.7, 9.8, 9.9, 9.10, 9.11
    /// </summary>
    [Property(MaxTest = 100)]
    public Property RefreshVariantAsync_AnyOperationSequence_IndexEqualsRebuildFromSource()
    {
        return Prop.ForAll(
            OperationsArb(),
            async operations =>
            {
                // Arrange.
                var fixture = CreateFixture();
                var failures = new List<string>();

                // Act.
                for (var step = 0; step < operations.Count && failures.Count == 0; step++)
                {
                    await ApplyAsync(fixture, operations[step]);
                    await CollectDifferencesAsync(fixture, $"after step {step} ({operations[step]})", failures);
                }

                var before = await TakeSnapshotAsync(fixture);
                foreach (var dish in fixture.SavedDishRepository.All)
                    await fixture.Updater.RefreshVariantAsync(dish.HouseholdId, dish.Id, CancellationToken.None);
                var after = await TakeSnapshotAsync(fixture);

                // Assert.
                if (!before.Variants.SequenceEqual(after.Variants) || !before.Families.SequenceEqual(after.Families))
                    failures.Add("A second refresh of every dish changed the index.");

                return (failures.Count == 0)
                    .Label(string.Join(" ", failures));
            });
    }

    private static async Task ApplyAsync(Fixture fixture, Operation operation)
    {
        var householdId = fixture.HouseholdIds[operation.Household];
        var word = Words[operation.Word % Words.Length];
        var ownDishes = fixture.SavedDishRepository.All.Where(x => x.HouseholdId == householdId).OrderBy(x => x.Id).ToList();
        var ownDish = ownDishes.Count == 0 ? null : ownDishes[operation.Index % ownDishes.Count];
        var otherRows = fixture.VariantRepository.All
            .Where(x => x.HouseholdId != householdId)
            .OrderBy(x => x.FamilyId)
            .ThenBy(x => x.SavedDishId)
            .ToList();
        var otherRow = otherRows.Count == 0 ? null : otherRows[operation.Index % otherRows.Count];

        switch (operation.Kind)
        {
            // Create, which also reactivates a deleted dish with the same description.
            case 0:
            case 1:
                await fixture.SavedDishHandler.CreateAsync(householdId, word);
                break;
            case 2 when ownDish is not null:
                await fixture.SavedDishHandler.UpdateAsync(householdId, ownDish.Id, word);
                break;
            case 3 when ownDish is not null:
                await fixture.SavedDishHandler.DeleteAsync(householdId, ownDish.Id);
                break;
            case 4 when ownDish is not null:
                await fixture.SavedDishHandler.SetPublicAsync(householdId, ownDish.Id, true);
                break;
            case 5 when ownDish is not null:
                await fixture.SavedDishHandler.SetPublicAsync(householdId, ownDish.Id, false);
                break;
            case 6 when otherRow is not null:
                await fixture.PublicDishHandler.CopyAsync(householdId, otherRow.FamilyId, otherRow.ContentHash, operation.Word % 2 == 0 ? null : word);
                break;
            case 7 when ownDish is not null:
                await fixture.SavedDishHandler.DuplicateAsync(householdId, ownDish.Id, word);
                break;
            case 8 when ownDish is not null && otherRow is not null:
                await fixture.SavedDishHandler.ReplaceContentAsync(householdId, ownDish.Id, otherRow.FamilyId, otherRow.ContentHash);
                break;
            case 9 when ownDish is not null:
                await fixture.RecipeHandler.UpdateSummaryAsync(householdId, ownDish.Id, new UpdateSummaryRequest(word, null, null), CancellationToken.None);
                break;
            case 10 when ownDish is not null:
                await fixture.RecipeHandler.UpdateIngredientsAsync(
                    householdId,
                    ownDish.Id,
                    new UpdateIngredientsRequest(new List<IngredientDto> { new(Guid.NewGuid(), 1 + operation.Word, UnitOfMeasurement.None, word, 0) }),
                    CancellationToken.None);
                break;
            case 11 when ownDish is not null:
                await fixture.RecipeHandler.UpdateInstructionsAsync(
                    householdId,
                    ownDish.Id,
                    new UpdateInstructionsRequest(new List<CookingInstructionDto> { new(Guid.NewGuid(), word, 0) }),
                    CancellationToken.None);
                break;
            // Clearing the recipe content changes the hash without adding a new value.
            case 12 when ownDish is not null:
                await fixture.RecipeHandler.UpdateIngredientsAsync(
                    householdId,
                    ownDish.Id,
                    new UpdateIngredientsRequest(new List<IngredientDto>()),
                    CancellationToken.None);
                break;
        }
    }

    private static async Task CollectDifferencesAsync(Fixture fixture, string label, List<string> failures)
    {
        var stored = await TakeSnapshotAsync(fixture);
        var storedChangedAt = stored.Variants.ToDictionary(x => (x.FamilyId, x.HouseholdId, x.SavedDishId), x => x.ChangedAt);
        var rebuilt = await PublicDishIndexReferenceModel.RebuildAsync(
            fixture.SavedDishRepository.All,
            fixture.ContentLoader,
            (familyId, householdId, savedDishId) => storedChangedAt.GetValueOrDefault((familyId, householdId, savedDishId)));
        var rebuiltVariants = SortVariants(rebuilt.Variants);
        var rebuiltFamilies = SortFamilies(rebuilt.Families);

        if (!stored.Variants.SequenceEqual(rebuiltVariants))
            failures.Add($"Stored variants differ from the rebuild {label}: stored [{string.Join("; ", stored.Variants)}] rebuilt [{string.Join("; ", rebuiltVariants)}].");
        if (!stored.Families.SequenceEqual(rebuiltFamilies))
            failures.Add($"Stored families differ from the rebuild {label}: stored [{string.Join("; ", stored.Families)}] rebuilt [{string.Join("; ", rebuiltFamilies)}].");
    }

    private static async Task<PublicDishIndexSnapshot> TakeSnapshotAsync(Fixture fixture)
    {
        var families = await fixture.FamilyRepository.GetAllAsync();
        return new PublicDishIndexSnapshot(SortVariants(fixture.VariantRepository.All), SortFamilies(families));
    }

    private static List<PublicDishVariant> SortVariants(IEnumerable<PublicDishVariant> variants) =>
        variants.OrderBy(x => x.FamilyId).ThenBy(x => x.HouseholdId).ThenBy(x => x.SavedDishId).ToList();

    private static List<PublicDishFamily> SortFamilies(IEnumerable<PublicDishFamily> families) =>
        families.OrderBy(x => x.FamilyId).ToList();

    private static Fixture CreateFixture()
    {
        var savedDishRepository = new FakeSavedDishRepository();
        var recipeSummaryRepository = new FakeRecipeSummaryRepository();
        var ingredientRepository = new FakeIngredientRepository();
        var cookingInstructionRepository = new FakeCookingInstructionRepository();
        var ingredientCheckRepository = new FakeIngredientCheckRepository();
        var variantRepository = new FakePublicDishVariantRepository();
        var familyRepository = new FakePublicDishFamilyRepository();
        var dishRepository = new FakeDishRepository();
        var dayPlanDishLinkRepository = new FakeDayPlanDishLinkRepository();

        var contentLoader = new DishContentLoader(
            savedDishRepository,
            recipeSummaryRepository,
            ingredientRepository,
            cookingInstructionRepository);
        var updater = new PublicDishIndexUpdater(savedDishRepository, contentLoader, variantRepository, familyRepository);
        var converter = new SavedDishRecordConverter(dishRepository, dayPlanDishLinkRepository, NullLogger<SavedDishRecordConverter>.Instance);

        var savedDishHandler = new SavedDishHandler(
            savedDishRepository,
            dishRepository,
            dayPlanDishLinkRepository,
            recipeSummaryRepository,
            ingredientRepository,
            cookingInstructionRepository,
            converter,
            updater,
            contentLoader,
            ingredientCheckRepository,
            variantRepository);
        var publicDishHandler = new PublicDishHandler(
            familyRepository,
            variantRepository,
            savedDishRepository,
            recipeSummaryRepository,
            ingredientRepository,
            cookingInstructionRepository,
            contentLoader,
            converter,
            updater);
        var recipeHandler = new RecipeHandler(
            savedDishRepository,
            recipeSummaryRepository,
            ingredientRepository,
            cookingInstructionRepository,
            ingredientCheckRepository,
            updater);

        var householdIds = Enumerable.Range(0, HouseholdCount).Select(_ => Guid.NewGuid()).ToList();

        return new Fixture(
            householdIds,
            savedDishHandler,
            publicDishHandler,
            recipeHandler,
            updater,
            contentLoader,
            savedDishRepository,
            variantRepository,
            familyRepository);
    }

    private static Arbitrary<List<Operation>> OperationsArb()
    {
        var operationGen = Gen.Choose(0, OperationKindCount - 1).SelectMany(kind =>
            Gen.Choose(0, HouseholdCount - 1).SelectMany(household =>
                Gen.Choose(0, 20).SelectMany(index =>
                    Gen.Choose(0, 11).Select(word =>
                        new Operation(kind, household, index, word)))));

        var gen = Gen.Choose(1, 40)
            .SelectMany(count => Gen.ListOf(operationGen, count))
            .Select(x => x.ToList());

        return Arb.From(gen);
    }

    private record Operation(int Kind, int Household, int Index, int Word);

    private record Fixture(
        List<Guid> HouseholdIds,
        SavedDishHandler SavedDishHandler,
        PublicDishHandler PublicDishHandler,
        RecipeHandler RecipeHandler,
        PublicDishIndexUpdater Updater,
        DishContentLoader ContentLoader,
        FakeSavedDishRepository SavedDishRepository,
        FakePublicDishVariantRepository VariantRepository,
        FakePublicDishFamilyRepository FamilyRepository);
}
