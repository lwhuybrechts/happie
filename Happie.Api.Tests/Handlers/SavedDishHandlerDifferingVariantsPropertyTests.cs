using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;
using Happie.Api.Domain;
using Happie.Api.Handlers;
using Happie.Api.Infrastructure.Repositories;
using Happie.Api.Services;
using Happie.Api.Tests.Fakes;
using Happie.Shared.Domain;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace Happie.Api.Tests.Handlers;

/// <summary>
/// Property tests for the differing variants flag of <see cref="SavedDishHandler.GetAllActiveAsync"/> against in-memory
/// repositories with the real <see cref="PublicDishIndexUpdater"/> and <see cref="DishContentLoader"/>.
/// </summary>
public class SavedDishHandlerDifferingVariantsPropertyTests
{
    private const int HouseholdCount = 3;

    // Feature: public-dishes, Property 9: HasDifferingVariants equals the reference model
    /// <summary>
    /// For any households holding variants of a family in any visibility state, a dish has HasDifferingVariants exactly
    /// when it has a family and at least one visible variant of another household has different content. Hidden variants
    /// and variants of the own household never set it, and exchanging the roles of the households keeps the result.
    /// Validates: Requirements 3.5, 6.9, 7.1, 7.4
    /// </summary>
    [Property(MaxTest = 100)]
    public Property GetAllActiveAsync_AnyVariantStates_HasDifferingVariantsEqualsReferenceModel()
    {
        return Prop.ForAll(
            ScenarioArb(),
            async scenario =>
            {
                // Arrange.
                var failures = new List<string>();
                var expected = CreateExpectedFlags(scenario);

                // Act.
                var actual = await GetActualFlagsAsync(scenario, [0, 1, 2]);
                var swapped = await GetActualFlagsAsync(scenario, [2, 0, 1]);

                // Assert.
                for (var index = 0; index < scenario.Dishes.Count; index++)
                {
                    if (expected.GetValueOrDefault(index) != actual.GetValueOrDefault(index))
                        failures.Add($"Dish {index}: expected {expected.GetValueOrDefault(index)} but got {actual.GetValueOrDefault(index)}.");
                    if (actual.GetValueOrDefault(index) != swapped.GetValueOrDefault(index))
                        failures.Add($"Dish {index}: result {actual.GetValueOrDefault(index)} changed to {swapped.GetValueOrDefault(index)} after swapping households.");
                }

                return (failures.Count == 0)
                    .Label(string.Join(" ", failures));
            });
    }

    // Reference model: the flag per index of every active dish, using plain content comparison.
    private static Dictionary<int, bool> CreateExpectedFlags(Scenario scenario)
    {
        var flags = new Dictionary<int, bool>();
        for (var index = 0; index < scenario.Dishes.Count; index++)
        {
            var dish = scenario.Dishes[index];
            if (dish.IsDeleted)
                continue;

            flags[index] = dish.FamilyIndex >= 0 && scenario.Dishes.Any(x =>
                x.FamilyIndex == dish.FamilyIndex &&
                x.HouseholdIndex != dish.HouseholdIndex &&
                x is { IsPublic: true, IsDeleted: false } &&
                x.ContentKey != dish.ContentKey);
        }

        return flags;
    }

    // Seeds the dishes with the households mapped through the given permutation and returns the flag per dish index.
    private static async Task<Dictionary<int, bool>> GetActualFlagsAsync(Scenario scenario, int[] permutation)
    {
        var savedDishRepository = new FakeSavedDishRepository();
        var recipeSummaryRepository = new FakeRecipeSummaryRepository();
        var ingredientRepository = new FakeIngredientRepository();
        var cookingInstructionRepository = new FakeCookingInstructionRepository();
        var variantRepository = new FakePublicDishVariantRepository();
        var familyRepository = new FakePublicDishFamilyRepository();
        var dishRepositoryMock = new Mock<IDishRepository>();
        var dayPlanDishLinkRepositoryMock = new Mock<IDayPlanDishLinkRepository>();

        var contentLoader = new DishContentLoader(
            savedDishRepository,
            recipeSummaryRepository,
            ingredientRepository,
            cookingInstructionRepository);
        var updater = new PublicDishIndexUpdater(savedDishRepository, contentLoader, variantRepository, familyRepository);
        var sut = new SavedDishHandler(
            savedDishRepository,
            dishRepositoryMock.Object,
            dayPlanDishLinkRepositoryMock.Object,
            recipeSummaryRepository,
            ingredientRepository,
            cookingInstructionRepository,
            new SavedDishRecordConverter(dishRepositoryMock.Object, dayPlanDishLinkRepositoryMock.Object, NullLogger<SavedDishRecordConverter>.Instance),
            updater,
            contentLoader,
            new Mock<IIngredientCheckRepository>().Object,
            variantRepository);

        var householdIds = Enumerable.Range(0, HouseholdCount).Select(_ => Guid.NewGuid()).ToArray();
        var familyIds = Enumerable.Range(0, 2).Select(_ => Guid.NewGuid()).ToArray();
        var dishIds = scenario.Dishes.Select(_ => Guid.NewGuid()).ToList();
        var joinedAt = new DateTimeOffset(2024, 1, 1, 0, 0, 0, TimeSpan.Zero);

        for (var index = 0; index < scenario.Dishes.Count; index++)
        {
            var spec = scenario.Dishes[index];
            var householdId = householdIds[permutation[spec.HouseholdIndex]];
            var dishId = dishIds[index];

            await savedDishRepository.UpsertAsync(new SavedDish(
                dishId,
                householdId,
                spec.Description,
                spec.IsDeleted,
                IsPublic: spec.IsPublic,
                DishFamilyId: spec.FamilyIndex >= 0 ? familyIds[spec.FamilyIndex] : null,
                DishFamilyJoinedAt: spec.FamilyIndex >= 0 ? joinedAt : null));
            await recipeSummaryRepository.UpsertAsync(new RecipeSummary(householdId, dishId, spec.Summary, null, null));
            await ingredientRepository.BatchUpsertAsync(spec.IngredientNames
                .Select((x, position) => new Ingredient(Guid.NewGuid(), householdId, dishId, position + 1, UnitOfMeasurement.None, x, position))
                .ToList());
            await cookingInstructionRepository.BatchUpsertAsync(spec.InstructionTexts
                .Select((x, position) => new CookingInstruction(Guid.NewGuid(), householdId, dishId, x, position))
                .ToList());
        }

        for (var index = 0; index < scenario.Dishes.Count; index++)
        {
            var householdId = householdIds[permutation[scenario.Dishes[index].HouseholdIndex]];
            await updater.RefreshVariantAsync(householdId, dishIds[index]);
        }

        var flags = new Dictionary<int, bool>();
        foreach (var householdId in householdIds)
        {
            var dishes = await sut.GetAllActiveAsync(householdId);
            foreach (var dish in dishes)
                flags[dishIds.IndexOf(dish.Id)] = dish.HasDifferingVariants;
        }

        return flags;
    }

    private static Arbitrary<Scenario> ScenarioArb()
    {
        var wordGen = Gen.Elements("rice", "beans");

        var dishGen = Gen.Choose(0, HouseholdCount - 1).SelectMany(householdIndex =>
            Gen.Choose(-1, 1).SelectMany(familyIndex =>
                wordGen.SelectMany(description =>
                    Gen.OneOf(Gen.Constant<string?>(null), Gen.Constant<string?>("simple")).SelectMany(summary =>
                        Gen.Choose(0, 1).SelectMany(count => Gen.ListOf(wordGen, count)).SelectMany(ingredientNames =>
                            Gen.Choose(0, 1).SelectMany(count => Gen.ListOf(wordGen, count)).SelectMany(instructionTexts =>
                                Gen.Elements(true, false).SelectMany(isPublic =>
                                    Gen.Frequency([(4, Gen.Constant(false)), (1, Gen.Constant(true))]).Select(isDeleted =>
                                        new DishSpec(
                                            householdIndex,
                                            familyIndex,
                                            description,
                                            summary,
                                            ingredientNames.ToList(),
                                            instructionTexts.ToList(),
                                            isPublic,
                                            isDeleted)))))))));

        var gen = Gen.Choose(1, 9)
            .SelectMany(count => Gen.ListOf(dishGen, count))
            .Select(x => new Scenario(x.ToList()));

        return Arb.From(gen);
    }

    private record Scenario(List<DishSpec> Dishes);

    private record DishSpec(
        int HouseholdIndex,
        int FamilyIndex,
        string Description,
        string? Summary,
        List<string> IngredientNames,
        List<string> InstructionTexts,
        bool IsPublic,
        bool IsDeleted)
    {
        // Content identity used by the reference model instead of the production hash.
        public string ContentKey =>
            $"{Description}|{Summary}|{string.Join(",", IngredientNames)}|{string.Join(",", InstructionTexts)}";
    }
}
