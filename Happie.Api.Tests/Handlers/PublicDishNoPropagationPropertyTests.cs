using System.Text.Json;
using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;
using Happie.Api.Domain;
using Happie.Api.Handlers;
using Happie.Api.Infrastructure.Repositories;
using Happie.Api.Services;
using Happie.Api.Tests.Fakes;
using Happie.Shared.Contracts;
using Happie.Shared.Domain;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace Happie.Api.Tests.Handlers;

/// <summary>
/// Property tests that a change to one variant of a dish family leaves every other variant untouched, using the real
/// <see cref="SavedDishHandler"/>, <see cref="RecipeHandler"/>, <see cref="PublicDishIndexUpdater"/> and
/// <see cref="DishContentLoader"/> against in-memory repositories.
/// </summary>
public class PublicDishNoPropagationPropertyTests
{
    // Feature: public-dishes, Property 6: No propagation between variants
    /// <summary>
    /// For any family and any edit, rename, publish, or delete of one variant, the stored content and flags of every
    /// other variant stay unchanged.
    /// Validates: Requirements 1.7, 4.10, 8.7
    /// </summary>
    [Property(MaxTest = 100)]
    public Property Handlers_ChangeOneVariant_LeaveOtherVariantsUnchanged()
    {
        return Prop.ForAll(
            ScenarioArb(),
            async scenario =>
            {
                // Arrange.
                var fixture = await CreateFixtureAsync(scenario);
                var target = scenario.Variants[0];
                var others = scenario.Variants.Skip(1).ToList();
                var before = await SnapshotAsync(fixture, others);

                // Act.
                await ApplyOperationAsync(fixture, target, scenario.Operation, scenario.NewText);

                // Assert.
                var after = await SnapshotAsync(fixture, others);
                return before.SequenceEqual(after)
                    .Label($"Operation {scenario.Operation} on one variant changed another variant.");
            });
    }

    private static async Task ApplyOperationAsync(Fixture fixture, VariantSpec target, Operation operation, string newText)
    {
        switch (operation)
        {
            case Operation.Rename:
                await fixture.SavedDishSut.UpdateAsync(target.HouseholdId, target.DishId, $"{newText} {target.DishId}");
                break;
            case Operation.Publish:
                await fixture.SavedDishSut.SetPublicAsync(target.HouseholdId, target.DishId, true);
                break;
            case Operation.Unpublish:
                await fixture.SavedDishSut.SetPublicAsync(target.HouseholdId, target.DishId, false);
                break;
            case Operation.Delete:
                await fixture.SavedDishSut.DeleteAsync(target.HouseholdId, target.DishId);
                break;
            case Operation.EditSummary:
                await fixture.RecipeSut.UpdateSummaryAsync(
                    target.HouseholdId,
                    target.DishId,
                    new UpdateSummaryRequest(newText, 30, 4),
                    CancellationToken.None);
                break;
            case Operation.EditIngredients:
                await fixture.RecipeSut.UpdateIngredientsAsync(
                    target.HouseholdId,
                    target.DishId,
                    new UpdateIngredientsRequest(new List<IngredientDto> { new(Guid.NewGuid(), 2, UnitOfMeasurement.None, newText, 0) }),
                    CancellationToken.None);
                break;
            case Operation.EditInstructions:
                await fixture.RecipeSut.UpdateInstructionsAsync(
                    target.HouseholdId,
                    target.DishId,
                    new UpdateInstructionsRequest(new List<CookingInstructionDto> { new(Guid.NewGuid(), newText, 0) }),
                    CancellationToken.None);
                break;
            default:
                throw new InvalidOperationException($"Unhandled operation {operation}.");
        }
    }

    // Serializes everything stored for each variant: the dish row, the recipe rows and the index row.
    private static async Task<List<string>> SnapshotAsync(Fixture fixture, List<VariantSpec> variants)
    {
        var snapshots = new List<string>();
        foreach (var variant in variants)
        {
            var dish = await fixture.SavedDishRepository.GetAsync(variant.HouseholdId, variant.DishId);
            var summary = await fixture.RecipeSummaryRepository.GetAsync(variant.HouseholdId, variant.DishId);
            var ingredients = await fixture.IngredientRepository.GetAllAsync(variant.HouseholdId, variant.DishId);
            var instructions = await fixture.CookingInstructionRepository.GetAllAsync(variant.HouseholdId, variant.DishId);
            var indexRow = await fixture.VariantRepository.GetAsync(variant.FamilyId, variant.HouseholdId, variant.DishId);

            snapshots.Add(JsonSerializer.Serialize(new object?[] { dish, summary, ingredients, instructions, indexRow }));
        }

        return snapshots;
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
        var dishRepositoryMock = new Mock<IDishRepository>();
        var dayPlanDishLinkRepositoryMock = new Mock<IDayPlanDishLinkRepository>();

        var contentLoader = new DishContentLoader(
            savedDishRepository,
            recipeSummaryRepository,
            ingredientRepository,
            cookingInstructionRepository);
        var updater = new PublicDishIndexUpdater(savedDishRepository, contentLoader, variantRepository, familyRepository);

        for (var position = 0; position < scenario.Variants.Count; position++)
        {
            var variant = scenario.Variants[position];
            await savedDishRepository.UpsertAsync(new SavedDish(
                variant.DishId,
                variant.HouseholdId,
                variant.Description,
                false,
                IsPublic: variant.IsPublic,
                DishFamilyId: variant.FamilyId,
                DishFamilyJoinedAt: new DateTimeOffset(2024, 1, 1, 0, 0, 0, TimeSpan.Zero).AddDays(position)));
            await recipeSummaryRepository.UpsertAsync(new RecipeSummary(variant.HouseholdId, variant.DishId, variant.Summary, 20, 2));
            await ingredientRepository.BatchUpsertAsync(variant.IngredientNames
                .Select((x, index) => new Ingredient(Guid.NewGuid(), variant.HouseholdId, variant.DishId, index + 1, UnitOfMeasurement.None, x, index))
                .ToList());
            await cookingInstructionRepository.BatchUpsertAsync(variant.InstructionTexts
                .Select((x, index) => new CookingInstruction(Guid.NewGuid(), variant.HouseholdId, variant.DishId, x, index))
                .ToList());
            await updater.RefreshVariantAsync(variant.HouseholdId, variant.DishId, CancellationToken.None);
        }

        var savedDishSut = new SavedDishHandler(
            savedDishRepository,
            dishRepositoryMock.Object,
            dayPlanDishLinkRepositoryMock.Object,
            recipeSummaryRepository,
            ingredientRepository,
            cookingInstructionRepository,
            new SavedDishRecordConverter(dishRepositoryMock.Object, dayPlanDishLinkRepositoryMock.Object, NullLogger<SavedDishRecordConverter>.Instance),
            updater,
            contentLoader,
            ingredientCheckRepository,
            variantRepository);
        var recipeSut = new RecipeHandler(
            savedDishRepository,
            recipeSummaryRepository,
            ingredientRepository,
            cookingInstructionRepository,
            ingredientCheckRepository,
            updater);

        return new Fixture(
            savedDishSut,
            recipeSut,
            savedDishRepository,
            recipeSummaryRepository,
            ingredientRepository,
            cookingInstructionRepository,
            variantRepository);
    }

    private static Arbitrary<Scenario> ScenarioArb()
    {
        var wordGen = Gen.Elements("rice", "beans", "soup", "curry", "pasta", "salad", "stew", "bread");

        var variantGen = ArbMap.Default.GeneratorFor<Guid>().SelectMany(householdId =>
            ArbMap.Default.GeneratorFor<Guid>().SelectMany(dishId =>
                wordGen.SelectMany(description =>
                    wordGen.SelectMany(summary =>
                        Gen.Choose(0, 3).SelectMany(count => Gen.ListOf(wordGen, count)).SelectMany(ingredientNames =>
                            Gen.Choose(0, 3).SelectMany(count => Gen.ListOf(wordGen, count)).SelectMany(instructionTexts =>
                                Gen.Elements(true, false).Select(isPublic =>
                                    new VariantSpec(
                                        householdId,
                                        dishId,
                                        Guid.Empty,
                                        description,
                                        summary,
                                        ingredientNames.ToList(),
                                        instructionTexts.ToList(),
                                        isPublic))))))));

        var gen = ArbMap.Default.GeneratorFor<Guid>().SelectMany(familyId =>
            Gen.Choose(2, 4).SelectMany(count => Gen.ListOf(variantGen, count)).SelectMany(variants =>
                Gen.Elements(Enum.GetValues<Operation>()).SelectMany(operation =>
                    wordGen.Select(newText =>
                        new Scenario(
                            variants.Select(x => x with { FamilyId = familyId }).ToList(),
                            operation,
                            newText)))));

        // Households and dishes must be distinct, otherwise two variants would share stored rows.
        return Arb.From(gen.Where(x =>
            x.Variants.Select(y => y.HouseholdId).Distinct().Count() == x.Variants.Count &&
            x.Variants.Select(y => y.DishId).Distinct().Count() == x.Variants.Count));
    }

    private enum Operation
    {
        Rename,
        Publish,
        Unpublish,
        Delete,
        EditSummary,
        EditIngredients,
        EditInstructions,
    }

    private record VariantSpec(
        Guid HouseholdId,
        Guid DishId,
        Guid FamilyId,
        string Description,
        string Summary,
        List<string> IngredientNames,
        List<string> InstructionTexts,
        bool IsPublic);

    private record Scenario(List<VariantSpec> Variants, Operation Operation, string NewText);

    private record Fixture(
        SavedDishHandler SavedDishSut,
        RecipeHandler RecipeSut,
        FakeSavedDishRepository SavedDishRepository,
        FakeRecipeSummaryRepository RecipeSummaryRepository,
        FakeIngredientRepository IngredientRepository,
        FakeCookingInstructionRepository CookingInstructionRepository,
        FakePublicDishVariantRepository VariantRepository);
}
