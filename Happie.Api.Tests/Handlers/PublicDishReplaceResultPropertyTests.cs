using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;
using Happie.Api.Domain;
using Happie.Api.Handlers;
using Happie.Api.Results;
using Happie.Api.Services;
using Happie.Api.Tests.Fakes;
using Happie.Shared.Domain;
using Microsoft.Extensions.Logging.Abstractions;

namespace Happie.Api.Tests.Handlers;

/// <summary>
/// Property tests for the result of <see cref="SavedDishHandler.ReplaceContentAsync"/> against in-memory
/// repositories with the real handler, <see cref="PublicDishIndexUpdater"/>, and <see cref="DishContentLoader"/>.
/// </summary>
public class PublicDishReplaceResultPropertyTests
{
    // Feature: public-dishes, Property 14: Replace result
    /// <summary>
    /// For any target dish and any group of another household, after replacing the content of the target its content
    /// hash equals the hash of the group, and its IsPublic flag, family, and household are unchanged.
    /// Validates: Requirements 8.3, 8.6
    /// </summary>
    [Property(MaxTest = 100)]
    public Property ReplaceContentAsync_AnyTargetAndGroup_TargetHashEqualsGroupHashAndFlagsUnchanged()
    {
        return Prop.ForAll(
            ScenarioArb(),
            async scenario =>
            {
                // Arrange.
                var fixture = await CreateFixtureAsync(scenario);

                // Act.
                var result = await fixture.SavedDishHandler.ReplaceContentAsync(
                    fixture.TargetHouseholdId,
                    fixture.TargetDishId,
                    fixture.FamilyId,
                    fixture.GroupHash);

                // Assert.
                var stored = await fixture.SavedDishRepository.GetAsync(fixture.TargetHouseholdId, fixture.TargetDishId);
                var content = await fixture.ContentLoader.LoadAsync(fixture.TargetHouseholdId, fixture.TargetDishId);
                var targetHash = content is null ? "missing" : DishContentHasher.Compute(content);

                var replaced = (result.Outcome == SavedDishReplaceOutcome.Replaced)
                    .Label($"Expected Replaced but got {result.Outcome}.");
                var hashEqual = (targetHash == fixture.GroupHash)
                    .Label($"Target hash {targetHash} differs from group hash {fixture.GroupHash}.");
                var flagsUnchanged = (stored is not null
                        && stored.IsPublic == scenario.TargetIsPublic
                        && stored.DishFamilyId == fixture.TargetFamilyId
                        && stored.HouseholdId == fixture.TargetHouseholdId)
                    .Label($"IsPublic, family, or household of the target changed: {stored}.");

                return replaced.And(hashEqual).And(flagsUnchanged);
            });
    }

    private static async Task<Fixture> CreateFixtureAsync(Scenario scenario)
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

        var familyId = Guid.NewGuid();
        var joinedAt = new DateTimeOffset(2024, 1, 1, 0, 0, 0, TimeSpan.Zero);

        // The public source dish of another household, indexed through the real updater.
        var sourceHouseholdId = Guid.NewGuid();
        var sourceDishId = Guid.NewGuid();
        await savedDishRepository.UpsertAsync(new SavedDish(
            sourceDishId,
            sourceHouseholdId,
            scenario.Source.Description,
            false,
            HasContent: true,
            IsPublic: true,
            DishFamilyId: familyId,
            DishFamilyJoinedAt: joinedAt));
        await WriteContentAsync(recipeSummaryRepository, ingredientRepository, cookingInstructionRepository, sourceHouseholdId, sourceDishId, scenario.Source);
        await updater.RefreshVariantAsync(sourceHouseholdId, sourceDishId, CancellationToken.None);
        var groupHash = variantRepository.All.Single(x => x.HouseholdId == sourceHouseholdId).ContentHash;

        // The target dish of the household under test, with its own content and ingredient checks.
        var targetHouseholdId = Guid.NewGuid();
        var targetDishId = Guid.NewGuid();
        Guid? targetFamilyId = scenario.TargetFamily switch
        {
            TargetFamily.None => null,
            TargetFamily.Same => familyId,
            TargetFamily.Other => Guid.NewGuid(),
            _ => throw new InvalidOperationException($"Unknown target family {scenario.TargetFamily}."),
        };
        await savedDishRepository.UpsertAsync(new SavedDish(
            targetDishId,
            targetHouseholdId,
            scenario.Target.Description,
            false,
            HasContent: true,
            IsPublic: scenario.TargetIsPublic,
            DishFamilyId: targetFamilyId,
            DishFamilyJoinedAt: targetFamilyId is null ? null : joinedAt));
        await WriteContentAsync(recipeSummaryRepository, ingredientRepository, cookingInstructionRepository, targetHouseholdId, targetDishId, scenario.Target);
        var targetIngredients = await ingredientRepository.GetAllAsync(targetHouseholdId, targetDishId);
        foreach (var ingredient in targetIngredients)
            await ingredientCheckRepository.UpsertAsync(new IngredientCheck(targetHouseholdId, targetDishId, ingredient.Id, true));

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

        return new Fixture(
            savedDishHandler,
            savedDishRepository,
            contentLoader,
            targetHouseholdId,
            targetDishId,
            targetFamilyId,
            familyId,
            groupHash);
    }

    private static async Task WriteContentAsync(
        FakeRecipeSummaryRepository recipeSummaryRepository,
        FakeIngredientRepository ingredientRepository,
        FakeCookingInstructionRepository cookingInstructionRepository,
        Guid householdId,
        Guid savedDishId,
        ContentSpec content)
    {
        if (content.Summary is not null || content.CookingDurationMinutes is not null || content.Servings is not null)
            await recipeSummaryRepository.UpsertAsync(new RecipeSummary(householdId, savedDishId, content.Summary, content.CookingDurationMinutes, content.Servings));

        await ingredientRepository.BatchUpsertAsync(content.Ingredients
            .Select((x, index) => new Ingredient(Guid.NewGuid(), householdId, savedDishId, x.Amount, x.Unit, x.Name, index))
            .ToList());
        await cookingInstructionRepository.BatchUpsertAsync(content.Instructions
            .Select((x, index) => new CookingInstruction(Guid.NewGuid(), householdId, savedDishId, x, index))
            .ToList());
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

        // The descriptions differ, so the replace never conflicts with a dish of the target household.
        var sourceGen = wordGen.SelectMany(word =>
            ContentGen(word + " source", optionalWordGen, optionalNumberGen, ingredientGen, wordGen));
        var targetGen = wordGen.SelectMany(word =>
            ContentGen(word + " target", optionalWordGen, optionalNumberGen, ingredientGen, wordGen));

        var gen = sourceGen.SelectMany(source =>
            targetGen.SelectMany(target =>
                Gen.Elements(true, false).SelectMany(isPublic =>
                    Gen.Elements(Enum.GetValues<TargetFamily>()).Select(family =>
                        new Scenario(source, target, isPublic, family)))));

        return Arb.From(gen);
    }

    private static Gen<ContentSpec> ContentGen(
        string description,
        Gen<string?> optionalWordGen,
        Gen<int?> optionalNumberGen,
        Gen<IngredientSpec> ingredientGen,
        Gen<string> wordGen)
    {
        return optionalWordGen.SelectMany(summary =>
            optionalNumberGen.SelectMany(duration =>
                optionalNumberGen.SelectMany(servings =>
                    Gen.Choose(0, 4).SelectMany(count => Gen.ListOf(ingredientGen, count)).SelectMany(ingredients =>
                        Gen.Choose(0, 4).SelectMany(count => Gen.ListOf(wordGen, count)).Select(instructions =>
                            new ContentSpec(description, summary, duration, servings, ingredients.ToList(), instructions.ToList()))))));
    }

    private enum TargetFamily
    {
        None,
        Same,
        Other,
    }

    private record IngredientSpec(double Amount, UnitOfMeasurement Unit, string Name);

    private record ContentSpec(
        string Description,
        string? Summary,
        int? CookingDurationMinutes,
        int? Servings,
        List<IngredientSpec> Ingredients,
        List<string> Instructions);

    private record Scenario(ContentSpec Source, ContentSpec Target, bool TargetIsPublic, TargetFamily TargetFamily);

    private record Fixture(
        SavedDishHandler SavedDishHandler,
        FakeSavedDishRepository SavedDishRepository,
        DishContentLoader ContentLoader,
        Guid TargetHouseholdId,
        Guid TargetDishId,
        Guid? TargetFamilyId,
        Guid FamilyId,
        string GroupHash);
}
