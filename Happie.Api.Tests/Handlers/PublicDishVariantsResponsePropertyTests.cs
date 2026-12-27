using System.Text.Json;
using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;
using Happie.Api.Domain;
using Happie.Api.Handlers;
using Happie.Api.Http;
using Happie.Api.Services;
using Happie.Api.Tests.Fakes;
using Happie.Shared.Contracts;
using Happie.Shared.Domain;
using Microsoft.Extensions.Logging.Abstractions;

namespace Happie.Api.Tests.Handlers;

/// <summary>
/// Property tests that the public list and variants responses carry the current content of the owning dishes
/// and never expose household IDs, foreign dish IDs, hidden family IDs, or ingredient checks, using the real
/// <see cref="PublicDishHandler"/>, <see cref="SavedDishHandler"/>, <see cref="RecipeHandler"/> and
/// <see cref="DishVariantDtoMapper"/> against in-memory repositories.
/// </summary>
public class PublicDishVariantsResponsePropertyTests
{
    private static readonly string[] Words = { "rice", "beans", "soup", "curry", "pasta", "salad" };

    private static readonly DateTimeOffset JoinedAt = new(2024, 1, 1, 0, 0, 0, TimeSpan.Zero);

    // Feature: public-dishes, Property 11: Variants responses contain content and no foreign identifiers
    /// <summary>
    /// For any data, each returned group's content equals the current content of its owning household's dish, and the
    /// serialized public list and variants responses contain no household ID, no dish ID of another household, no
    /// family ID of a hidden variant, and no ingredient check.
    /// Validates: Requirements 2.7, 7.8, 13.3, 13.4, 17.6
    /// </summary>
    [Property(MaxTest = 100)]
    public Property VariantsResponses_AnyData_ContainContentAndNoForeignIdentifiers()
    {
        return Prop.ForAll(
            ScenarioArb(),
            async scenario =>
            {
                // Arrange.
                var fixture = await CreateFixtureAsync(scenario);
                var failures = new List<string>();

                // Act.
                var page = await fixture.PublicDishSut.GetPublicDishesAsync(fixture.RequesterId, null, 50, null);
                var pageResponse = new PublicDishPageResponse(
                    page.Items.Select(x => new PublicDishEntryDto(x.FamilyId, x.Description, x.HouseholdCount, x.LastChangedAt)).ToList(),
                    page.NextPageToken);
                var publicVariants = await fixture.PublicDishSut.GetVariantsAsync(fixture.RequesterId, fixture.VisibleFamilyId);
                var publicResponse = publicVariants is null
                    ? null
                    : new DishVariantsResponse(
                        publicVariants.FamilyId,
                        publicVariants.HasOwnVersion,
                        publicVariants.Groups.Select(x => DishVariantDtoMapper.ToDto(x.Group, x.Content, differsFromOwn: false)).ToList());
                var ownVariants = fixture.OwnDishId is { } ownDishId
                    ? await fixture.SavedDishSut.GetOwnVariantsAsync(fixture.RequesterId, ownDishId)
                    : null;
                var ownResponse = ownVariants is null
                    ? null
                    : new DishVariantsResponse(
                        ownVariants.FamilyId,
                        HasOwnVersion: true,
                        ownVariants.Groups.Select(x => DishVariantDtoMapper.ToDto(x.Group, x.Content, x.DiffersFromOwn)).ToList());

                // Assert.
                var expectedContentByHash = await LoadExpectedContentAsync(fixture);
                CheckGroups(publicResponse?.Groups, expectedContentByHash, "public variants", failures);
                CheckGroups(ownResponse?.Groups, expectedContentByHash, "own variants", failures);

                if ((publicResponse is null) != (expectedContentByHash.Count == 0))
                    failures.Add("The public variants response is missing or unexpected.");
                if (ownResponse is not null && ownResponse.Groups.Count != expectedContentByHash.Count)
                    failures.Add("The own variants response does not list every visible group.");

                var forbiddenForList = fixture.ForbiddenIds.Concat(expectedContentByHash.Count == 0 ? new[] { fixture.VisibleFamilyId } : Array.Empty<Guid>());
                CheckSerialized(pageResponse, forbiddenForList, fixture.IngredientIds, "public list", failures);
                if (publicResponse is not null)
                    CheckSerialized(publicResponse, fixture.ForbiddenIds, fixture.IngredientIds, "public variants", failures);
                if (ownResponse is not null)
                    CheckSerialized(ownResponse, fixture.ForbiddenIds, fixture.IngredientIds, "own variants", failures);

                return (failures.Count == 0)
                    .Label(string.Join(" ", failures));
            });
    }

    private static void CheckGroups(
        IReadOnlyList<DishVariantGroupDto>? groups,
        Dictionary<string, string> expectedContentByHash,
        string label,
        List<string> failures)
    {
        foreach (var group in groups ?? new List<DishVariantGroupDto>())
        {
            if (!expectedContentByHash.TryGetValue(group.ContentHash, out var expectedContent))
                failures.Add($"The {label} response has a group with hash {group.ContentHash} that no visible dish has.");
            else if (JsonSerializer.Serialize(group.Content) != expectedContent)
                failures.Add($"The {label} group content differs from the current content of the owning dish.");
        }
    }

    private static void CheckSerialized(object response, IEnumerable<Guid> forbiddenIds, IEnumerable<Guid> ingredientIds, string label, List<string> failures)
    {
        var json = JsonSerializer.Serialize(response, response.GetType());

        foreach (var id in forbiddenIds.Concat(ingredientIds))
        {
            if (json.Contains(id.ToString(), StringComparison.OrdinalIgnoreCase))
                failures.Add($"The {label} response contains the forbidden ID {id}.");
        }

        if (json.Contains("ischecked", StringComparison.OrdinalIgnoreCase) || json.Contains("householdid", StringComparison.OrdinalIgnoreCase))
            failures.Add($"The {label} response contains a forbidden property.");
    }

    // Maps the content hash of every visible dish of another household to its current content, read from the source tables.
    private static async Task<Dictionary<string, string>> LoadExpectedContentAsync(Fixture fixture)
    {
        var expected = new Dictionary<string, string>();
        foreach (var dish in fixture.SavedDishRepository.All.Where(x =>
                     x.HouseholdId != fixture.RequesterId && x.DishFamilyId == fixture.VisibleFamilyId && x is { IsPublic: true, IsDeleted: false }))
        {
            var content = await fixture.ContentLoader.LoadAsync(dish.HouseholdId, dish.Id, CancellationToken.None);
            expected[DishContentHasher.Compute(content!)] = JsonSerializer.Serialize(DishVariantDtoMapper.ToDto(content!));
        }

        return expected;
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
        var recipeHandler = new RecipeHandler(
            savedDishRepository,
            recipeSummaryRepository,
            ingredientRepository,
            cookingInstructionRepository,
            ingredientCheckRepository,
            updater);

        var requesterId = Guid.NewGuid();
        var visibleFamilyId = Guid.NewGuid();
        var hiddenFamilyId = Guid.NewGuid();
        var forbiddenIds = new List<Guid> { requesterId, hiddenFamilyId };
        var ingredientIds = new List<Guid>();
        Guid? ownDishId = null;

        if (scenario.HasOwnDish)
        {
            ownDishId = Guid.NewGuid();
            var own = new VariantSpec(0, 1, 1, 1, Visible, false);
            await StoreAsync(ownDishId.Value, requesterId, visibleFamilyId, own);
        }

        var otherSpecs = scenario.Others.Select(x => (Spec: x, FamilyId: visibleFamilyId))
            .Concat(scenario.Hidden.Select(x => (Spec: x, FamilyId: hiddenFamilyId)))
            .ToList();
        foreach (var (spec, familyId) in otherSpecs)
        {
            var householdId = Guid.NewGuid();
            var dishId = Guid.NewGuid();
            forbiddenIds.Add(householdId);
            forbiddenIds.Add(dishId);
            await StoreAsync(dishId, householdId, familyId, spec);

            // Edits go through the handler, so the stored content and the index move together.
            if (spec.EditAfter)
            {
                await recipeHandler.UpdateSummaryAsync(
                    householdId,
                    dishId,
                    new UpdateSummaryRequest(Words[(spec.Summary + 1) % Words.Length], 45, 3),
                    CancellationToken.None);
            }
        }

        return new Fixture(
            requesterId,
            visibleFamilyId,
            ownDishId,
            forbiddenIds,
            ingredientIds,
            savedDishSut,
            publicDishSut,
            contentLoader,
            savedDishRepository);

        async Task StoreAsync(Guid dishId, Guid householdId, Guid familyId, VariantSpec spec)
        {
            await savedDishRepository.UpsertAsync(new SavedDish(
                dishId,
                householdId,
                Words[spec.Description % Words.Length],
                spec.Visibility == Deleted,
                IsPublic: spec.Visibility != Unpublished,
                DishFamilyId: familyId,
                DishFamilyJoinedAt: JoinedAt));
            await recipeSummaryRepository.UpsertAsync(new RecipeSummary(householdId, dishId, Words[spec.Summary % Words.Length], 20, 2));

            var ingredients = Enumerable.Range(0, spec.IngredientCount)
                .Select(x => new Ingredient(Guid.NewGuid(), householdId, dishId, x + 1, UnitOfMeasurement.None, Words[(spec.Summary + x) % Words.Length], x))
                .ToList();
            await ingredientRepository.BatchUpsertAsync(ingredients);
            foreach (var ingredient in ingredients)
            {
                ingredientIds.Add(ingredient.Id);
                await ingredientCheckRepository.UpsertAsync(new IngredientCheck(householdId, dishId, ingredient.Id, true));
            }

            await cookingInstructionRepository.BatchUpsertAsync(Enumerable.Range(0, spec.InstructionCount)
                .Select(x => new CookingInstruction(Guid.NewGuid(), householdId, dishId, Words[(spec.Description + x) % Words.Length], x))
                .ToList());
            await updater.RefreshVariantAsync(householdId, dishId, CancellationToken.None);
        }
    }

    private static Arbitrary<Scenario> ScenarioArb()
    {
        var variantGen = Gen.Choose(0, 5).SelectMany(description =>
            Gen.Choose(0, 5).SelectMany(summary =>
                Gen.Choose(0, 2).SelectMany(ingredientCount =>
                    Gen.Choose(0, 2).SelectMany(instructionCount =>
                        Gen.Choose(0, 2).SelectMany(visibility =>
                            Gen.Elements(true, false).Select(editAfter =>
                                new VariantSpec(description, summary, ingredientCount, instructionCount, visibility, editAfter)))))));

        var hiddenGen = variantGen.Select(x => x with { Visibility = x.Visibility == Visible ? Unpublished : x.Visibility });

        var gen = Gen.Elements(true, false).SelectMany(hasOwnDish =>
            Gen.Choose(0, 3).SelectMany(count => Gen.ListOf(variantGen, count)).SelectMany(others =>
                Gen.Choose(0, 2).SelectMany(count => Gen.ListOf(hiddenGen, count)).Select(hidden =>
                    new Scenario(hasOwnDish, others.ToList(), hidden.ToList()))));

        return Arb.From(gen);
    }

    private const int Visible = 0;

    private const int Unpublished = 1;

    private const int Deleted = 2;

    private record VariantSpec(int Description, int Summary, int IngredientCount, int InstructionCount, int Visibility, bool EditAfter);

    private record Scenario(bool HasOwnDish, List<VariantSpec> Others, List<VariantSpec> Hidden);

    private class Fixture
    {
        public Fixture(
            Guid requesterId,
            Guid visibleFamilyId,
            Guid? ownDishId,
            List<Guid> forbiddenIds,
            List<Guid> ingredientIds,
            SavedDishHandler savedDishHandler,
            PublicDishHandler publicDishHandler,
            DishContentLoader contentLoader,
            FakeSavedDishRepository savedDishRepository)
        {
            RequesterId = requesterId;
            VisibleFamilyId = visibleFamilyId;
            OwnDishId = ownDishId;
            ForbiddenIds = forbiddenIds;
            IngredientIds = ingredientIds;
            SavedDishSut = savedDishHandler;
            PublicDishSut = publicDishHandler;
            ContentLoader = contentLoader;
            SavedDishRepository = savedDishRepository;
        }

        public Guid RequesterId { get; }

        public Guid VisibleFamilyId { get; }

        public Guid? OwnDishId { get; }

        public List<Guid> ForbiddenIds { get; }

        public List<Guid> IngredientIds { get; }

        public SavedDishHandler SavedDishSut { get; }

        public PublicDishHandler PublicDishSut { get; }

        public DishContentLoader ContentLoader { get; }

        public FakeSavedDishRepository SavedDishRepository { get; }
    }
}
