using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;
using Happie.Api.Domain;
using Happie.Api.Handlers;
using Happie.Api.Results;
using Happie.Api.Services;
using Happie.Api.Tests.Fakes;
using Microsoft.Extensions.Logging.Abstractions;

namespace Happie.Api.Tests.Handlers;

/// <summary>
/// Property tests for <see cref="PublicDishHandler.GetPublicDishesAsync"/> against in-memory repositories.
/// </summary>
public class PublicDishListPropertyTests
{
    // Feature: public-dishes, Property 10: Public list contains exactly the missing families, ordered and paged
    /// <summary>
    /// For any index and household, the concatenation of all pages equals the families without an active dish of the
    /// household, filtered by a case-insensitive contains on the description when a search text is given, ordered by
    /// household count descending and then last change descending. Pages are disjoint, hold at most the page size,
    /// and the next page token is null exactly on the last page.
    /// Validates: Requirements 10.3, 10.4, 10.6, 11.2, 11.3, 11.4
    /// </summary>
    [Property(MaxTest = 100)]
    public Property GetPublicDishesAsync_AnyIndexAndHousehold_PagesContainExactlyTheMissingFamiliesInOrder()
    {
        return Prop.ForAll(
            ScenarioArb(),
            async scenario =>
            {
                // Arrange.
                var sut = await CreateSutAsync(scenario);
                var expected = CreateExpectedFamilyIds(scenario);

                // Act.
                var pages = await ReadAllPagesAsync(sut, scenario);

                // Assert.
                var failures = new List<string>();
                var actual = pages.SelectMany(x => x.Items).Select(x => x.FamilyId).ToList();
                if (!expected.SequenceEqual(actual))
                    failures.Add($"Expected {expected.Count} families in order but got {actual.Count} (search '{scenario.Search}').");

                if (actual.Distinct().Count() != actual.Count)
                    failures.Add("The pages are not disjoint.");

                if (pages.Any(x => x.Items.Count > scenario.PageSize))
                    failures.Add("A page holds more items than the page size.");

                if (pages.Take(pages.Count - 1).Any(x => x.NextPageToken is null))
                    failures.Add("A page before the last has no next page token.");

                if (pages[^1].NextPageToken is not null)
                    failures.Add("The last page has a next page token.");

                return (failures.Count == 0)
                    .Label(string.Join(" ", failures));
            });
    }

    private static async Task<List<PublicDishPageResult>> ReadAllPagesAsync(PublicDishHandler sut, Scenario scenario)
    {
        var pages = new List<PublicDishPageResult>();
        string? token = null;

        // The family count bounds the number of pages, which guards against a token that never ends.
        for (var guard = 0; guard <= scenario.Families.Count + 1; guard++)
        {
            var page = await sut.GetPublicDishesAsync(scenario.HouseholdId, scenario.Search, scenario.PageSize, token);
            pages.Add(page);
            if (page.NextPageToken is null)
                break;

            token = page.NextPageToken;
        }

        return pages;
    }

    private static async Task<PublicDishHandler> CreateSutAsync(Scenario scenario)
    {
        var savedDishRepository = new FakeSavedDishRepository();
        var recipeSummaryRepository = new FakeRecipeSummaryRepository();
        var ingredientRepository = new FakeIngredientRepository();
        var cookingInstructionRepository = new FakeCookingInstructionRepository();
        var variantRepository = new FakePublicDishVariantRepository();
        var familyRepository = new FakePublicDishFamilyRepository();

        var contentLoader = new DishContentLoader(
            savedDishRepository,
            recipeSummaryRepository,
            ingredientRepository,
            cookingInstructionRepository);
        var updater = new PublicDishIndexUpdater(savedDishRepository, contentLoader, variantRepository, familyRepository);
        var converter = new SavedDishRecordConverter(
            new FakeDishRepository(),
            new FakeDayPlanDishLinkRepository(),
            NullLogger<SavedDishRecordConverter>.Instance);

        foreach (var family in scenario.Families)
            await familyRepository.UpsertAsync(family.Family);

        foreach (var family in scenario.Families)
        {
            // The own household may hold an active dish, a deleted dish, or no dish in the family.
            if (family.OwnDish is not null)
                await savedDishRepository.UpsertAsync(new SavedDish(
                    Guid.NewGuid(),
                    scenario.HouseholdId,
                    "own " + family.Family.Description,
                    family.OwnDish == OwnDishState.Deleted,
                    DishFamilyId: family.Family.FamilyId));

            // A dish of another household in the family never hides the family.
            if (family.OtherHouseholdHasDish)
                await savedDishRepository.UpsertAsync(new SavedDish(
                    Guid.NewGuid(),
                    Guid.NewGuid(),
                    "other " + family.Family.Description,
                    false,
                    DishFamilyId: family.Family.FamilyId));
        }

        // An active dish without a family hides nothing.
        await savedDishRepository.UpsertAsync(new SavedDish(Guid.NewGuid(), scenario.HouseholdId, "no family", false));

        return new PublicDishHandler(
            familyRepository,
            variantRepository,
            savedDishRepository,
            recipeSummaryRepository,
            ingredientRepository,
            cookingInstructionRepository,
            contentLoader,
            converter,
            updater);
    }

    private static List<Guid> CreateExpectedFamilyIds(Scenario scenario)
    {
        var search = scenario.Search?.Trim();

        return scenario.Families
            .Where(x => x.OwnDish != OwnDishState.Active)
            .Select(x => x.Family)
            .Where(x => string.IsNullOrEmpty(search) || x.Description.ToLowerInvariant().Contains(search.ToLowerInvariant()))
            .OrderByDescending(x => x.HouseholdCount)
            .ThenByDescending(x => x.LastChangedAt)
            .Select(x => x.FamilyId)
            .ToList();
    }

    private static Arbitrary<Scenario> ScenarioArb()
    {
        var wordGen = Gen.Elements("Rice", "beans", "SOUP", "Curry", "pasta", "Salad", "stew", "bread");
        var ownDishGen = Gen.Elements<OwnDishState?>(null, null, OwnDishState.Active, OwnDishState.Deleted);
        var searchGen = Gen.OneOf(
            Gen.Constant<string?>(null),
            Gen.Constant<string?>(""),
            Gen.Constant<string?>("  "),
            wordGen.Select(x => (string?)x.ToLowerInvariant()),
            wordGen.Select(x => (string?)(" " + x.ToUpperInvariant() + " ")),
            Gen.Elements<string?>("r", "SO", "a", "zzz"));

        // The last change times are distinct, so the specified order is total.
        var gen = Gen.Choose(0, 12).SelectMany(count =>
            Gen.ListOf(
                wordGen.SelectMany(first =>
                    wordGen.SelectMany(second =>
                        Gen.Choose(1, 4).SelectMany(householdCount =>
                            ownDishGen.SelectMany(ownDish =>
                                Gen.Elements(true, false).Select(otherHasDish =>
                                    (Description: $"{first} {second}", HouseholdCount: householdCount, OwnDish: ownDish, OtherHouseholdHasDish: otherHasDish)))))),
                count).SelectMany(rows =>
                searchGen.SelectMany(search =>
                    Gen.Choose(1, 6).Select(pageSize =>
                    {
                        var families = rows
                            .Select((x, index) => new FamilySpec(
                                new PublicDishFamily(
                                    Guid.NewGuid(),
                                    x.Description,
                                    x.HouseholdCount,
                                    new DateTimeOffset(2024, 1, 1, 0, 0, 0, TimeSpan.Zero).AddHours(index)),
                                x.OwnDish,
                                x.OtherHouseholdHasDish))
                            .ToList();

                        return new Scenario(Guid.NewGuid(), families, search, pageSize);
                    }))));

        return Arb.From(gen);
    }

    private enum OwnDishState
    {
        Active,
        Deleted,
    }

    private record FamilySpec(PublicDishFamily Family, OwnDishState? OwnDish, bool OtherHouseholdHasDish);

    private record Scenario(Guid HouseholdId, List<FamilySpec> Families, string? Search, int PageSize);
}
