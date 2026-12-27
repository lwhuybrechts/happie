using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;
using Happie.Api.Domain;
using Happie.Api.Handlers;
using Happie.Api.Infrastructure.Repositories;
using Happie.Api.Results;
using Happie.Api.Services;
using Happie.Api.Tests.Fakes;
using Happie.Shared.Contracts;
using Happie.Shared.Domain;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace Happie.Api.Tests.Handlers;

/// <summary>
/// Property tests for the dish family link across <see cref="SavedDishHandler"/>, <see cref="RecipeHandler"/>
/// and <see cref="PublicDishHandler"/>, using in-memory repositories with the real
/// <see cref="PublicDishIndexUpdater"/> and <see cref="DishContentLoader"/>.
/// </summary>
public class DishFamilyLinkPropertyTests
{
    private const int HouseholdCount = 3;

    private static readonly string[] Words = { "rice", "beans", "soup", "curry", "pasta", "salad" };

    // Feature: public-dishes, Property 2: Family link assignment and stability
    /// <summary>
    /// For any dish without a family, a successful publish assigns one, and a plain create never produces a family.
    /// For any dish (with or without a family) and any copy or duplicate, the new dish and the source share one
    /// non-null DishFamilyId, equal to the source's previous family when it had one. For any later sequence of
    /// publish, unpublish, delete, reactivate, rename, and recipe operations, the DishFamilyId of every dish stays the same.
    /// Validates: Requirements 2.2, 2.3, 2.4, 2.5
    /// </summary>
    [Property(MaxTest = 100)]
    public Property Operations_AnySequence_AssignFamilyLinkOnceAndKeepItStable()
    {
        return Prop.ForAll(
            OperationsArb(),
            async operations =>
            {
                // Arrange.
                var fixture = CreateFixture();
                var householdIds = Enumerable.Range(0, HouseholdCount).Select(_ => Guid.NewGuid()).ToList();
                var dishes = new List<(Guid HouseholdId, Guid DishId)>();
                var failures = new List<string>();

                foreach (var householdId in householdIds)
                {
                    var created = await fixture.SavedDishSut.CreateAsync(householdId, "seed");
                    dishes.Add((householdId, created.SavedDish!.Id));
                }

                // Act.
                foreach (var operation in operations)
                {
                    var before = TakeSnapshot(fixture.SavedDishRepository);
                    var householdId = householdIds[operation.Household];
                    var ownDishes = dishes.Where(x => x.HouseholdId == householdId).ToList();
                    var description = $"{Words[operation.Word % Words.Length]}{operation.Pick % 3}";
                    (Guid HouseholdId, Guid DishId)? source = ownDishes.Count == 0
                        ? null
                        : ownDishes[operation.Pick % ownDishes.Count];
                    (Guid HouseholdId, Guid DishId)? duplicateSource = null;
                    (Guid HouseholdId, Guid DishId)? publishedSource = null;
                    Guid? copyFamilyId = null;
                    SavedDish? created = null;

                    switch (operation.Kind)
                    {
                        case OperationKind.Create:
                            var createResult = await fixture.SavedDishSut.CreateAsync(householdId, description);
                            if (createResult.Outcome == SavedDishCreateOutcome.Created)
                            {
                                created = createResult.SavedDish;
                                dishes.Add((householdId, createResult.SavedDish!.Id));
                            }

                            break;
                        case OperationKind.Duplicate when source is not null:
                            var duplicateResult = await fixture.SavedDishSut.DuplicateAsync(householdId, source.Value.DishId, description);
                            if (duplicateResult.Outcome == SavedDishDuplicateOutcome.Created)
                            {
                                created = duplicateResult.SavedDish;
                                duplicateSource = source;
                                dishes.Add((householdId, duplicateResult.SavedDish!.Id));
                            }

                            break;
                        case OperationKind.Copy:
                            var page = await fixture.PublicDishSut.GetPublicDishesAsync(householdId, null, 50, null);
                            if (page.Items.Count == 0)
                                break;

                            var family = page.Items[operation.Pick % page.Items.Count];
                            var variants = await fixture.PublicDishSut.GetVariantsAsync(householdId, family.FamilyId);
                            if (variants is null || variants.Groups.Count == 0)
                                break;

                            var group = variants.Groups[operation.Word % variants.Groups.Count];
                            var replacement = operation.Flag ? description : null;
                            var copyResult = await fixture.PublicDishSut.CopyAsync(householdId, family.FamilyId, group.Group.ContentHash, replacement);
                            if (copyResult.Outcome == PublicDishCopyOutcome.Created)
                            {
                                created = copyResult.SavedDish;
                                copyFamilyId = family.FamilyId;
                                dishes.Add((householdId, copyResult.SavedDish!.Id));
                            }

                            break;
                        case OperationKind.Publish when source is not null:
                            var publishResult = await fixture.SavedDishSut.SetPublicAsync(householdId, source.Value.DishId, operation.Flag);
                            if (publishResult.Outcome == SavedDishPublishOutcome.Updated && operation.Flag)
                                publishedSource = source;

                            break;
                        case OperationKind.Delete when source is not null:
                            await fixture.SavedDishSut.DeleteAsync(householdId, source.Value.DishId);
                            break;
                        case OperationKind.Rename when source is not null:
                            await fixture.SavedDishSut.UpdateAsync(householdId, source.Value.DishId, description);
                            break;
                        case OperationKind.Summary when source is not null:
                            await fixture.RecipeSut.UpdateSummaryAsync(
                                householdId,
                                source.Value.DishId,
                                new UpdateSummaryRequest(description, 10 + operation.Pick % 5, 2),
                                CancellationToken.None);
                            break;
                        case OperationKind.Ingredients when source is not null:
                            await fixture.RecipeSut.UpdateIngredientsAsync(
                                householdId,
                                source.Value.DishId,
                                new UpdateIngredientsRequest(CreateIngredients(description, operation.Pick % 3)),
                                CancellationToken.None);
                            break;
                        case OperationKind.Instructions when source is not null:
                            await fixture.RecipeSut.UpdateInstructionsAsync(
                                householdId,
                                source.Value.DishId,
                                new UpdateInstructionsRequest(CreateInstructions(description, operation.Pick % 3)),
                                CancellationToken.None);
                            break;
                    }

                    var after = TakeSnapshot(fixture.SavedDishRepository);

                    // Assert (per operation): no existing dish changes its family, except the source of a duplicate that had none.
                    foreach (var (key, previousFamilyId) in before)
                    {
                        var isAssignedSource = duplicateSource is { } assigned && (assigned.HouseholdId, assigned.DishId) == key && previousFamilyId is null;
                        if (isAssignedSource)
                            continue;

                        // A publish may assign a family to a dish that had none.
                        var isPublishedSource = publishedSource is { } published && (published.HouseholdId, published.DishId) == key && previousFamilyId is null;
                        if (isPublishedSource)
                        {
                            if (after[key] is null)
                                failures.Add($"{operation} did not assign a family to the published dish {key.DishId}.");

                            continue;
                        }

                        if (after[key] != previousFamilyId)
                            failures.Add($"{operation} changed the family of {key.DishId} from {previousFamilyId} to {after[key]}.");
                    }

                    if (duplicateSource is { } duplicated && created is not null)
                    {
                        var sourceKey = (duplicated.HouseholdId, duplicated.DishId);
                        var previous = before[sourceKey];
                        if (after[sourceKey] is null || created.DishFamilyId != after[sourceKey])
                            failures.Add($"{operation} gave source {after[sourceKey]} and duplicate {created.DishFamilyId} no shared non-null family.");
                        if (previous is not null && after[sourceKey] != previous)
                            failures.Add($"{operation} replaced the source family {previous} with {after[sourceKey]}.");
                        if (created.CopiedFromDishId != duplicated.DishId)
                            failures.Add($"{operation} did not record the duplicate source.");
                    }
                    else if (copyFamilyId is { } copiedFamilyId && created is not null)
                    {
                        var sourceFamilyId = created.CopiedFromDishId is { } copiedFrom
                            ? fixture.SavedDishRepository.All.SingleOrDefault(x => x.Id == copiedFrom)?.DishFamilyId
                            : null;
                        if (created.DishFamilyId != copiedFamilyId || sourceFamilyId != copiedFamilyId)
                            failures.Add($"{operation} gave copy {created.DishFamilyId} and source {sourceFamilyId} instead of family {copiedFamilyId}.");
                    }
                    else if (created is not null && created.DishFamilyId is not null)
                        failures.Add($"{operation} created a dish with family {created.DishFamilyId}.");

                    if (after.Count != before.Count + (created is null ? 0 : 1))
                        failures.Add($"{operation} changed the dish count from {before.Count} to {after.Count}.");
                }

                // Assert.
                return (failures.Count == 0)
                    .Label(string.Join(" ", failures));
            });
    }

    private static Dictionary<(Guid HouseholdId, Guid DishId), Guid?> TakeSnapshot(FakeSavedDishRepository repository) =>
        repository.All.ToDictionary(x => (x.HouseholdId, x.Id), x => x.DishFamilyId);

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

        var savedDishSut = new SavedDishHandler(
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
        var recipeSut = new RecipeHandler(
            savedDishRepository,
            recipeSummaryRepository,
            ingredientRepository,
            cookingInstructionRepository,
            ingredientCheckRepository,
            updater);
        var publicDishSut = new PublicDishHandler(
            familyRepository,
            variantRepository,
            savedDishRepository,
            recipeSummaryRepository,
            ingredientRepository,
            cookingInstructionRepository,
            contentLoader,
            converter,
            updater);

        return new Fixture(savedDishSut, recipeSut, publicDishSut, savedDishRepository);
    }

    private static List<IngredientDto> CreateIngredients(string name, int count) =>
        Enumerable.Range(0, count)
            .Select(x => new IngredientDto(Guid.NewGuid(), 1 + x, UnitOfMeasurement.None, $"{name}{x}", x))
            .ToList();

    private static List<CookingInstructionDto> CreateInstructions(string text, int count) =>
        Enumerable.Range(0, count)
            .Select(x => new CookingInstructionDto(Guid.NewGuid(), $"{text}{x}", x))
            .ToList();

    private static Arbitrary<List<Operation>> OperationsArb()
    {
        var kinds = Enum.GetValues<OperationKind>();
        var operationGen = Gen.Elements(kinds).SelectMany(kind =>
            Gen.Choose(0, HouseholdCount - 1).SelectMany(household =>
                Gen.Choose(0, 50).SelectMany(pick =>
                    Gen.Choose(0, 50).SelectMany(word =>
                        Gen.Elements(true, false).Select(flag =>
                            new Operation(kind, household, pick, word, flag))))));

        var gen = Gen.Choose(1, 25)
            .SelectMany(count => Gen.ListOf(operationGen, count))
            .Select(x => x.ToList());

        return Arb.From(gen);
    }

    private enum OperationKind
    {
        Create,
        Duplicate,
        Copy,
        Publish,
        Delete,
        Rename,
        Summary,
        Ingredients,
        Instructions,
    }

    private record Operation(OperationKind Kind, int Household, int Pick, int Word, bool Flag);

    private record Fixture(
        SavedDishHandler SavedDishSut,
        RecipeHandler RecipeSut,
        PublicDishHandler PublicDishSut,
        FakeSavedDishRepository SavedDishRepository);
}
