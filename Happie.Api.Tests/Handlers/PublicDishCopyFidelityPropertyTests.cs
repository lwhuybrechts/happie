using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;
using Happie.Api.Domain;
using Happie.Api.Handlers;
using Happie.Api.Infrastructure.Repositories;
using Happie.Api.Results;
using Happie.Api.Services;
using Happie.Api.Tests.Fakes;
using Happie.Shared.Domain;
using Microsoft.Extensions.Logging.Abstractions;

namespace Happie.Api.Tests.Handlers;

/// <summary>
/// Property tests for the copy fidelity of <see cref="PublicDishHandler.CopyAsync"/> and
/// <see cref="SavedDishHandler.DuplicateAsync"/> against in-memory repositories with the real handlers,
/// <see cref="PublicDishIndexUpdater"/>, and <see cref="DishContentLoader"/>.
/// </summary>
public class PublicDishCopyFidelityPropertyTests
{
    // Feature: public-dishes, Property 5: Copy fidelity
    /// <summary>
    /// For any source dish with content, the copy's content hash equals the source's hash, every ingredient and
    /// instruction ID of the copy differs from the source's IDs, the copy has no ingredient checks, and the source's
    /// stored data is unchanged. This test covers the public copy of a dish of another household.
    /// Validates: Requirements 4.1, 4.2, 4.9, 6.2
    /// </summary>
    [Property(MaxTest = 100)]
    public Property CopyAsync_AnySourceWithContent_CopiesContentWithNewIdsAndLeavesSourceUnchanged()
    {
        return Prop.ForAll(
            ScenarioArb(),
            async scenario =>
            {
                // Arrange.
                var fixture = await CreateFixtureAsync(scenario, usePublicSource: true);
                var hash = await ComputeHashAsync(fixture, fixture.SourceHouseholdId, fixture.SourceDishId, null);
                var before = await SnapshotAsync(fixture);
                var requestedDescription = scenario.UseNewDescription ? scenario.NewDescription : null;

                // Act.
                var result = await fixture.PublicDishHandler.CopyAsync(
                    fixture.OtherHouseholdId,
                    fixture.FamilyId,
                    hash,
                    requestedDescription);

                // Assert.
                var failures = await CollectFailuresAsync(
                    fixture,
                    before,
                    result.Outcome == PublicDishCopyOutcome.Created,
                    result.Outcome.ToString(),
                    result.SavedDish,
                    fixture.OtherHouseholdId);
                return (failures.Count == 0)
                    .Label(string.Join(" ", failures));
            });
    }

    // Feature: public-dishes, Property 5: Copy fidelity
    /// <summary>
    /// For any source dish with content, the duplicate's content hash equals the source's hash, every ingredient and
    /// instruction ID of the duplicate differs from the source's IDs, the duplicate has no ingredient checks, and the
    /// source's stored data is unchanged apart from the family link it may receive.
    /// Validates: Requirements 4.1, 4.2, 4.9, 6.2
    /// </summary>
    [Property(MaxTest = 100)]
    public Property DuplicateAsync_AnySourceWithContent_CopiesContentWithNewIdsAndLeavesSourceUnchanged()
    {
        return Prop.ForAll(
            ScenarioArb(),
            async scenario =>
            {
                // Arrange.
                var fixture = await CreateFixtureAsync(scenario, usePublicSource: scenario.SourceHasFamily);
                var before = await SnapshotAsync(fixture);

                // Act.
                var result = await fixture.SavedDishHandler.DuplicateAsync(
                    fixture.SourceHouseholdId,
                    fixture.SourceDishId,
                    scenario.NewDescription);

                // Assert.
                var failures = await CollectFailuresAsync(
                    fixture,
                    before,
                    result.Outcome == SavedDishDuplicateOutcome.Created,
                    result.Outcome.ToString(),
                    result.SavedDish,
                    fixture.SourceHouseholdId);
                return (failures.Count == 0)
                    .Label(string.Join(" ", failures));
            });
    }

    private static async Task<List<string>> CollectFailuresAsync(
        Fixture fixture,
        Snapshot before,
        bool created,
        string outcome,
        SavedDish? copy,
        Guid copyHouseholdId)
    {
        var failures = new List<string>();
        if (!created || copy is null)
        {
            failures.Add($"Expected Created but got {outcome}.");
            return failures;
        }

        // The copy's description differs from the source, so it is put back before hashing.
        var copyHash = await ComputeHashAsync(fixture, copyHouseholdId, copy.Id, before.Dish.Description);
        var sourceHash = await ComputeHashAsync(fixture, fixture.SourceHouseholdId, fixture.SourceDishId, null);
        if (copyHash != sourceHash)
            failures.Add($"Copy hash {copyHash} differs from source hash {sourceHash}.");

        var copyIngredients = await fixture.IngredientRepository.GetAllAsync(copyHouseholdId, copy.Id);
        var copyInstructions = await fixture.CookingInstructionRepository.GetAllAsync(copyHouseholdId, copy.Id);
        var copyChecks = await fixture.IngredientCheckRepository.GetAllAsync(copyHouseholdId, copy.Id);

        if (copyIngredients.Count != before.Ingredients.Count || copyInstructions.Count != before.Instructions.Count)
            failures.Add("The copy does not have as many ingredients and instructions as the source.");

        var sourceIngredientIds = before.Ingredients.Select(x => x.Id).ToHashSet();
        if (copyIngredients.Any(x => sourceIngredientIds.Contains(x.Id)))
            failures.Add("A copied ingredient reuses a source ingredient ID.");

        var sourceInstructionIds = before.Instructions.Select(x => x.Id).ToHashSet();
        if (copyInstructions.Any(x => sourceInstructionIds.Contains(x.Id)))
            failures.Add("A copied instruction reuses a source instruction ID.");

        if (copyChecks.Count != 0)
            failures.Add($"The copy has {copyChecks.Count} ingredient checks.");

        var after = await SnapshotAsync(fixture);
        // The duplicate may give a source without a family a new family link, so only unset family fields are left out.
        var comparableDish = before.Dish with
        {
            DishFamilyId = before.Dish.DishFamilyId ?? after.Dish.DishFamilyId,
            DishFamilyJoinedAt = before.Dish.DishFamilyJoinedAt ?? after.Dish.DishFamilyJoinedAt,
        };
        if (after.Dish != comparableDish
            || before.Summary != after.Summary
            || !before.Ingredients.SequenceEqual(after.Ingredients)
            || !before.Instructions.SequenceEqual(after.Instructions)
            || !before.Checks.SequenceEqual(after.Checks))
            failures.Add($"The stored data of the source changed.");

        return failures;
    }

    private static async Task<string> ComputeHashAsync(Fixture fixture, Guid householdId, Guid savedDishId, string? description)
    {
        var content = await fixture.ContentLoader.LoadAsync(householdId, savedDishId);
        if (content is null)
            return "missing";

        return DishContentHasher.Compute(description is null ? content : content with { Description = description });
    }

    private static async Task<Snapshot> SnapshotAsync(Fixture fixture)
    {
        var dish = (await fixture.SavedDishRepository.GetAsync(fixture.SourceHouseholdId, fixture.SourceDishId))!;
        var summary = (await fixture.RecipeSummaryRepository.GetAllByHouseholdAsync(fixture.SourceHouseholdId))
            .SingleOrDefault(x => x.SavedDishId == fixture.SourceDishId);
        var ingredients = await fixture.IngredientRepository.GetAllAsync(fixture.SourceHouseholdId, fixture.SourceDishId);
        var instructions = await fixture.CookingInstructionRepository.GetAllAsync(fixture.SourceHouseholdId, fixture.SourceDishId);
        var checks = (await fixture.IngredientCheckRepository.GetAllAsync(fixture.SourceHouseholdId, fixture.SourceDishId))
            .OrderBy(x => x.IngredientId)
            .ToList();

        return new Snapshot(dish, summary, ingredients.ToList(), instructions.ToList(), checks);
    }

    private static async Task<Fixture> CreateFixtureAsync(Scenario scenario, bool usePublicSource)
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
        var converter = new SavedDishRecordConverter(
            dishRepository,
            dayPlanDishLinkRepository,
            NullLogger<SavedDishRecordConverter>.Instance);

        var sourceHouseholdId = Guid.NewGuid();
        var sourceDishId = Guid.NewGuid();
        var familyId = Guid.NewGuid();
        var hasFamily = usePublicSource || scenario.SourceHasFamily;

        await savedDishRepository.UpsertAsync(new SavedDish(
            sourceDishId,
            sourceHouseholdId,
            scenario.Description,
            false,
            HasContent: true,
            IsPublic: usePublicSource,
            DishFamilyId: hasFamily ? familyId : null,
            DishFamilyJoinedAt: hasFamily ? new DateTimeOffset(2024, 1, 1, 0, 0, 0, TimeSpan.Zero) : null));
        await recipeSummaryRepository.UpsertAsync(new RecipeSummary(
            sourceHouseholdId,
            sourceDishId,
            scenario.Summary,
            scenario.CookingDurationMinutes,
            scenario.Servings));

        var ingredients = scenario.Ingredients
            .Select((x, index) => new Ingredient(Guid.NewGuid(), sourceHouseholdId, sourceDishId, x.Amount, x.Unit, x.Name, index))
            .ToList();
        await ingredientRepository.BatchUpsertAsync(ingredients);
        await cookingInstructionRepository.BatchUpsertAsync(scenario.Instructions
            .Select((x, index) => new CookingInstruction(Guid.NewGuid(), sourceHouseholdId, sourceDishId, x, index))
            .ToList());

        // Every other ingredient is checked off, the rest is explicitly unchecked.
        for (var index = 0; index < ingredients.Count; index++)
            await ingredientCheckRepository.UpsertAsync(new IngredientCheck(sourceHouseholdId, sourceDishId, ingredients[index].Id, index % 2 == 0));

        if (usePublicSource)
            await updater.RefreshVariantAsync(sourceHouseholdId, sourceDishId, CancellationToken.None);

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

        return new Fixture(
            savedDishHandler,
            publicDishHandler,
            savedDishRepository,
            recipeSummaryRepository,
            ingredientRepository,
            cookingInstructionRepository,
            ingredientCheckRepository,
            contentLoader,
            sourceHouseholdId,
            sourceDishId,
            Guid.NewGuid(),
            familyId);
    }

    private static Arbitrary<Scenario> ScenarioArb()
    {
        var wordGen = Gen.Elements("rice", "beans", "soup", "curry", "pasta", "salad", "stew", "bread");
        var unitGen = Gen.Elements(Enum.GetValues<UnitOfMeasurement>());
        var ingredientGen = Gen.Choose(1, 500).SelectMany(amount =>
            unitGen.SelectMany(unit =>
                wordGen.Select(name => new IngredientSpec(amount, unit, name))));
        var optionalNumberGen = Gen.OneOf(Gen.Constant<int?>(null), Gen.Choose(1, 240).Select(x => (int?)x));
        var optionalWordGen = Gen.OneOf(Gen.Constant<string?>(null), wordGen.Select(x => (string?)x));

        // The source always has at least one ingredient, so it always has content.
        var gen = wordGen.SelectMany(description =>
            optionalWordGen.SelectMany(summary =>
                optionalNumberGen.SelectMany(duration =>
                    optionalNumberGen.SelectMany(servings =>
                        Gen.Choose(1, 4).SelectMany(count => Gen.ListOf(ingredientGen, count)).SelectMany(ingredients =>
                            Gen.Choose(0, 4).SelectMany(count => Gen.ListOf(wordGen, count)).SelectMany(instructions =>
                                Gen.Elements(true, false).SelectMany(sourceHasFamily =>
                                    Gen.Elements(true, false).SelectMany(useNewDescription =>
                                        wordGen.Select(suffix =>
                                            new Scenario(
                                                description,
                                                summary,
                                                duration,
                                                servings,
                                                ingredients.ToList(),
                                                instructions.ToList(),
                                                sourceHasFamily,
                                                useNewDescription,
                                                // Never equal to the source description, which has no such suffix.
                                                $"{description} {suffix} copy"))))))))));

        return Arb.From(gen);
    }

    private record IngredientSpec(double Amount, UnitOfMeasurement Unit, string Name);

    private record Scenario(
        string Description,
        string? Summary,
        int? CookingDurationMinutes,
        int? Servings,
        List<IngredientSpec> Ingredients,
        List<string> Instructions,
        bool SourceHasFamily,
        bool UseNewDescription,
        string NewDescription);

    private record Snapshot(
        SavedDish Dish,
        RecipeSummary? Summary,
        List<Ingredient> Ingredients,
        List<CookingInstruction> Instructions,
        List<IngredientCheck> Checks);

    private record Fixture(
        SavedDishHandler SavedDishHandler,
        PublicDishHandler PublicDishHandler,
        FakeSavedDishRepository SavedDishRepository,
        FakeRecipeSummaryRepository RecipeSummaryRepository,
        FakeIngredientRepository IngredientRepository,
        FakeCookingInstructionRepository CookingInstructionRepository,
        FakeIngredientCheckRepository IngredientCheckRepository,
        DishContentLoader ContentLoader,
        Guid SourceHouseholdId,
        Guid SourceDishId,
        Guid OtherHouseholdId,
        Guid FamilyId);
}
