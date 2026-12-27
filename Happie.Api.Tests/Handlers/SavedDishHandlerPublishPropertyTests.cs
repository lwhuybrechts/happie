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
using Moq;

namespace Happie.Api.Tests.Handlers;

/// <summary>
/// Property tests for <see cref="SavedDishHandler.SetPublicAsync"/> against in-memory repositories
/// with the real <see cref="PublicDishIndexUpdater"/> and <see cref="DishContentLoader"/>.
/// </summary>
public class SavedDishHandlerPublishPropertyTests
{
    // Feature: public-dishes, Property 1: Publish round trip
    /// <summary>
    /// For any active dish (with or without a family) and any sequence of publish and unpublish calls, the stored IsPublic equals
    /// the last requested value, and publishing again after unpublishing restores the same variant row (same hash)
    /// and family row.
    /// Validates: Requirements 1.3, 3.4
    /// </summary>
    [Property(MaxTest = 100)]
    public Property SetPublicAsync_AnySequence_StoresLastValueAndRestoresIndexRows()
    {
        return Prop.ForAll(
            ScenarioArb(),
            async scenario =>
            {
                // Arrange.
                var fixture = CreateFixture(scenario);
                var failures = new List<string>();
                PublicDishVariant? firstVariant = null;
                PublicDishFamily? firstFamily = null;

                // Act.
                foreach (var isPublic in scenario.Sequence)
                {
                    var result = await fixture.Sut.SetPublicAsync(scenario.HouseholdId, scenario.DishId, isPublic);

                    var stored = fixture.SavedDishRepository.All.Single();
                    var variants = fixture.VariantRepository.All;
                    var families = await fixture.FamilyRepository.GetAllAsync();

                    if (result.Outcome != SavedDishPublishOutcome.Updated)
                        failures.Add($"Expected Updated but got {result.Outcome}.");
                    if (stored.IsPublic != isPublic)
                        failures.Add($"Stored IsPublic {stored.IsPublic} differs from requested {isPublic}.");
                    if (variants.Count != (isPublic ? 1 : 0) || families.Count != (isPublic ? 1 : 0))
                    {
                        failures.Add($"Expected {(isPublic ? 1 : 0)} index rows but found {variants.Count} variants and {families.Count} families.");
                        continue;
                    }

                    if (!isPublic)
                        continue;

                    // The first published state is the reference for every later republish.
                    firstVariant ??= variants[0];
                    firstFamily ??= families[0];
                    // The change times are set when the row is written again, so they are left out of the comparison.
                    if (variants[0] != firstVariant with { ChangedAt = variants[0].ChangedAt })
                        failures.Add($"Variant row {variants[0]} differs from the first published row {firstVariant}.");
                    if (families[0] != firstFamily with { LastChangedAt = families[0].LastChangedAt })
                        failures.Add($"Family row {families[0]} differs from the first published row {firstFamily}.");
                }

                // Assert.
                return (failures.Count == 0)
                    .Label(string.Join(" ", failures));
            });
    }

    private static Fixture CreateFixture(Scenario scenario)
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

        savedDishRepository.UpsertAsync(new SavedDish(
            scenario.DishId,
            scenario.HouseholdId,
            scenario.Description,
            false,
            DishFamilyId: scenario.FamilyId,
            DishFamilyJoinedAt: scenario.FamilyId is null ? null : scenario.JoinedAt)).GetAwaiter().GetResult();
        recipeSummaryRepository.UpsertAsync(new RecipeSummary(
            scenario.HouseholdId,
            scenario.DishId,
            scenario.Summary,
            null,
            null)).GetAwaiter().GetResult();
        ingredientRepository.BatchUpsertAsync(scenario.IngredientNames
            .Select((x, index) => new Ingredient(Guid.NewGuid(), scenario.HouseholdId, scenario.DishId, index + 1, UnitOfMeasurement.None, x, index))
            .ToList()).GetAwaiter().GetResult();
        cookingInstructionRepository.BatchUpsertAsync(scenario.InstructionTexts
            .Select((x, index) => new CookingInstruction(Guid.NewGuid(), scenario.HouseholdId, scenario.DishId, x, index))
            .ToList()).GetAwaiter().GetResult();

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

        return new Fixture(sut, savedDishRepository, variantRepository, familyRepository);
    }

    private static Arbitrary<Scenario> ScenarioArb()
    {
        var wordGen = Gen.Elements("rice", "beans", "soup", "curry", "pasta", "salad", "stew", "bread");

        var gen = ArbMap.Default.GeneratorFor<Guid>().SelectMany(householdId =>
            ArbMap.Default.GeneratorFor<Guid>().SelectMany(dishId =>
                Gen.OneOf(Gen.Constant<Guid?>(null), ArbMap.Default.GeneratorFor<Guid>().Select(x => (Guid?)x)).SelectMany(familyId =>
                    wordGen.SelectMany(description =>
                        Gen.OneOf(Gen.Constant<string?>(null), wordGen.Select(x => (string?)x)).SelectMany(summary =>
                            Gen.Choose(0, 3).SelectMany(count => Gen.ListOf(wordGen, count)).SelectMany(ingredientNames =>
                                Gen.Choose(0, 3).SelectMany(count => Gen.ListOf(wordGen, count)).SelectMany(instructionTexts =>
                                    Gen.Choose(1, 8).SelectMany(count => Gen.ListOf(Gen.Elements(true, false), count)).Select(sequence =>
                                        new Scenario(
                                            householdId,
                                            dishId,
                                            familyId,
                                            description,
                                            summary,
                                            ingredientNames.ToList(),
                                            instructionTexts.ToList(),
                                            sequence.ToList(),
                                            new DateTimeOffset(2024, 1, 1, 0, 0, 0, TimeSpan.Zero))))))))));

        return Arb.From(gen);
    }

    private record Scenario(
        Guid HouseholdId,
        Guid DishId,
        Guid? FamilyId,
        string Description,
        string? Summary,
        List<string> IngredientNames,
        List<string> InstructionTexts,
        List<bool> Sequence,
        DateTimeOffset JoinedAt);

    private record Fixture(
        SavedDishHandler Sut,
        FakeSavedDishRepository SavedDishRepository,
        FakePublicDishVariantRepository VariantRepository,
        FakePublicDishFamilyRepository FamilyRepository);
}
