using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;
using Happie.Api.Domain;
using Happie.Api.Handlers;
using Happie.Api.Infrastructure.Repositories;
using Happie.Api.Results;
using Happie.Api.Services;
using Happie.Api.Tests.Fakes;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace Happie.Api.Tests.Handlers;

/// <summary>
/// Property tests for the description rules of <see cref="PublicDishHandler.CopyAsync"/>,
/// <see cref="SavedDishHandler.DuplicateAsync"/>, and <see cref="SavedDishHandler.ReplaceContentAsync"/>
/// against in-memory repositories with the real handlers.
/// </summary>
public class PublicDishDescriptionRulesPropertyTests
{
    // Feature: public-dishes, Property 7: Description rules for copy, duplicate, and replace
    /// <summary>
    /// Copy fails with AlreadyExists and writes nothing exactly when the trimmed candidate equals, ignoring case,
    /// the description of a dish of the household, active or deleted.
    /// Validates: Requirements 4.6, 6.6, 6.7, 8.8
    /// </summary>
    [Property(MaxTest = 100)]
    public Property CopyAsync_AnyCandidate_FailsWithAlreadyExistsExactlyWhenDescriptionMatches()
    {
        return Prop.ForAll(
            ScenarioArb(),
            async scenario =>
            {
                // Arrange.
                var fixture = CreateFixture(scenario);
                var before = fixture.Snapshot();

                // Act.
                var result = await fixture.PublicDishHandler.CopyAsync(
                    scenario.HouseholdId,
                    scenario.FamilyId,
                    fixture.SourceContentHash,
                    scenario.Candidate);

                // Assert.
                var isAlreadyExists = result.Outcome == PublicDishCopyOutcome.AlreadyExists;
                var matches = IsValid(scenario.Candidate) && HasMatch(scenario, scenario.Candidate, false);
                var outcomeCorrect = (isAlreadyExists == matches)
                    .Label($"Candidate '{scenario.Candidate}' matches {matches} but outcome was {result.Outcome}.");
                var nothingWritten = (!isAlreadyExists || before == fixture.Snapshot())
                    .Label("AlreadyExists must not write anything.");

                return outcomeCorrect.And(nothingWritten);
            });
    }

    // Feature: public-dishes, Property 7: Description rules for copy, duplicate, and replace
    /// <summary>
    /// Duplicate fails with AlreadyExists and writes nothing exactly when the trimmed candidate equals, ignoring case,
    /// the description of a dish of the household, and with ValidationError exactly when the trimmed candidate is
    /// empty or longer than 100 characters.
    /// Validates: Requirements 4.6, 6.6, 6.7, 8.8
    /// </summary>
    [Property(MaxTest = 100)]
    public Property DuplicateAsync_AnyCandidate_FailsExactlyWhenDescriptionInvalidOrMatches()
    {
        return Prop.ForAll(
            ScenarioArb(),
            async scenario =>
            {
                // Arrange.
                var fixture = CreateFixture(scenario);
                var before = fixture.Snapshot();

                // Act.
                var result = await fixture.SavedDishHandler.DuplicateAsync(scenario.HouseholdId, scenario.TargetId, scenario.Candidate);

                // Assert.
                var valid = IsValid(scenario.Candidate);
                var matches = valid && HasMatch(scenario, scenario.Candidate, false);
                var validationCorrect = ((result.Outcome == SavedDishDuplicateOutcome.ValidationError) == !valid)
                    .Label($"Candidate '{scenario.Candidate}' valid {valid} but outcome was {result.Outcome}.");
                var existsCorrect = ((result.Outcome == SavedDishDuplicateOutcome.AlreadyExists) == matches)
                    .Label($"Candidate '{scenario.Candidate}' matches {matches} but outcome was {result.Outcome}.");
                var nothingWritten = (result.Outcome is not (SavedDishDuplicateOutcome.AlreadyExists or SavedDishDuplicateOutcome.ValidationError)
                        || before == fixture.Snapshot())
                    .Label("A failed duplicate must not write anything.");

                return validationCorrect.And(existsCorrect).And(nothingWritten);
            });
    }

    // Feature: public-dishes, Property 7: Description rules for copy, duplicate, and replace
    /// <summary>
    /// Replace fails with AlreadyExists and writes nothing exactly when the description of the replacing content
    /// equals, ignoring case, the description of another dish of the household, active or deleted.
    /// Validates: Requirements 4.6, 6.6, 6.7, 8.8
    /// </summary>
    [Property(MaxTest = 100)]
    public Property ReplaceContentAsync_AnySourceDescription_FailsWithAlreadyExistsExactlyWhenDescriptionMatchesAnotherDish()
    {
        return Prop.ForAll(
            ScenarioArb(),
            async scenario =>
            {
                // Arrange.
                var fixture = CreateFixture(scenario);
                var before = fixture.Snapshot();

                // Act.
                var result = await fixture.SavedDishHandler.ReplaceContentAsync(
                    scenario.HouseholdId,
                    scenario.TargetId,
                    scenario.FamilyId,
                    fixture.SourceContentHash);

                // Assert.
                var matches = HasMatch(scenario, scenario.SourceDescription, true);
                var outcomeCorrect = ((result.Outcome == SavedDishReplaceOutcome.AlreadyExists) == matches)
                    .Label($"Source description '{scenario.SourceDescription}' matches another dish {matches} but outcome was {result.Outcome}.");
                var replacedWhenFree = (matches || result.Outcome == SavedDishReplaceOutcome.Replaced)
                    .Label($"Expected Replaced but got {result.Outcome}.");
                var nothingWritten = (!matches || before == fixture.Snapshot())
                    .Label("AlreadyExists must not write anything.");

                return outcomeCorrect.And(replacedWhenFree).And(nothingWritten);
            });
    }

    // A description is valid when it is not empty and at most 100 characters after trimming.
    private static bool IsValid(string candidate)
    {
        var trimmed = candidate.Trim();
        return trimmed.Length is > 0 and <= 100;
    }

    // Whether the trimmed candidate equals, ignoring case, the description of a dish of the household.
    // The target dish is excluded when requested (replace compares with other dishes only).
    private static bool HasMatch(Scenario scenario, string candidate, bool excludeTarget)
    {
        var trimmed = candidate.Trim();
        return scenario.Dishes.Any(x =>
            (!excludeTarget || x.Id != scenario.TargetId)
            && string.Equals(x.Description, trimmed, StringComparison.OrdinalIgnoreCase));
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
        dishRepositoryMock
            .Setup(x => x.GetAllByPartitionAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<DishRecord>());
        dayPlanDishLinkRepositoryMock
            .Setup(x => x.GetAllByHouseholdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<DayPlanDishLink>());

        var contentLoader = new DishContentLoader(
            savedDishRepository,
            recipeSummaryRepository,
            ingredientRepository,
            cookingInstructionRepository);
        var updater = new PublicDishIndexUpdater(savedDishRepository, contentLoader, variantRepository, familyRepository);
        var converter = new SavedDishRecordConverter(
            dishRepositoryMock.Object,
            dayPlanDishLinkRepositoryMock.Object,
            NullLogger<SavedDishRecordConverter>.Instance);

        // The public source dish of another household, indexed through the real updater.
        var otherHouseholdId = Guid.NewGuid();
        var sourceDishId = Guid.NewGuid();
        var joinedAt = new DateTimeOffset(2024, 1, 1, 0, 0, 0, TimeSpan.Zero);
        savedDishRepository.UpsertAsync(new SavedDish(
            sourceDishId,
            otherHouseholdId,
            scenario.SourceDescription,
            false,
            IsPublic: true,
            DishFamilyId: scenario.FamilyId,
            DishFamilyJoinedAt: joinedAt)).GetAwaiter().GetResult();
        recipeSummaryRepository.UpsertAsync(new RecipeSummary(otherHouseholdId, sourceDishId, "Source summary", null, null)).GetAwaiter().GetResult();
        updater.RefreshVariantAsync(otherHouseholdId, sourceDishId).GetAwaiter().GetResult();
        var sourceContentHash = variantRepository.All.Single().ContentHash;

        // The dishes of the household under test.
        foreach (var dish in scenario.Dishes)
            savedDishRepository.UpsertAsync(new SavedDish(dish.Id, scenario.HouseholdId, dish.Description, dish.IsDeleted)).GetAwaiter().GetResult();

        var savedDishHandler = new SavedDishHandler(
            savedDishRepository,
            dishRepositoryMock.Object,
            dayPlanDishLinkRepositoryMock.Object,
            recipeSummaryRepository,
            ingredientRepository,
            cookingInstructionRepository,
            converter,
            updater,
            contentLoader,
            new Mock<IIngredientCheckRepository>().Object,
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
            variantRepository,
            familyRepository,
            sourceContentHash,
            scenario.HouseholdId);
    }

    private static Arbitrary<Scenario> ScenarioArb()
    {
        var wordGen = Gen.Elements("rice", "beans", "soup", "curry", "pasta", "salad", "stew", "bread", new string('a', 100));
        var caseGen = Gen.Elements<Func<string, string>>(x => x, x => x.ToUpperInvariant(), x => x.ToLowerInvariant());
        var casedWordGen = wordGen.SelectMany(word => caseGen.Select(change => change(word)));
        var paddingGen = Gen.Elements("", " ", "  ", "\t");

        // A candidate is a padded word, empty, whitespace only, or too long.
        var candidateGen = Gen.Frequency(
            (6, casedWordGen.SelectMany(word => paddingGen.SelectMany(left => paddingGen.Select(right => left + word + right)))),
            (1, paddingGen.Select(x => x)),
            (1, Gen.Constant(new string('b', 101))),
            (1, Gen.Constant(" " + new string('b', 101) + " ")));

        var dishGen = casedWordGen.SelectMany(description =>
            ArbMap.Default.GeneratorFor<Guid>().SelectMany(id =>
                Gen.Elements(true, false).Select(isDeleted => new DishInfo(id, description, isDeleted))));

        var gen = ArbMap.Default.GeneratorFor<Guid>().SelectMany(householdId =>
            ArbMap.Default.GeneratorFor<Guid>().SelectMany(familyId =>
                ArbMap.Default.GeneratorFor<Guid>().SelectMany(targetId =>
                    casedWordGen.SelectMany(targetDescription =>
                        Gen.Choose(0, 5).SelectMany(count => Gen.ListOf(dishGen, count)).SelectMany(others =>
                            casedWordGen.SelectMany(sourceDescription =>
                                candidateGen.Select(candidate =>
                                {
                                    // The target dish is active and is the source of a duplicate and the target of a replace.
                                    var dishes = others
                                        .Where(x => x.Id != targetId)
                                        .Prepend(new DishInfo(targetId, targetDescription, false))
                                        .ToList();
                                    return new Scenario(householdId, familyId, targetId, dishes, sourceDescription, candidate);
                                })))))));

        return Arb.From(gen);
    }

    private record DishInfo(Guid Id, string Description, bool IsDeleted);

    private record Scenario(
        Guid HouseholdId,
        Guid FamilyId,
        Guid TargetId,
        List<DishInfo> Dishes,
        string SourceDescription,
        string Candidate);

    private record Fixture(
        SavedDishHandler SavedDishHandler,
        PublicDishHandler PublicDishHandler,
        FakeSavedDishRepository SavedDishRepository,
        FakeRecipeSummaryRepository RecipeSummaryRepository,
        FakeIngredientRepository IngredientRepository,
        FakeCookingInstructionRepository CookingInstructionRepository,
        FakePublicDishVariantRepository VariantRepository,
        FakePublicDishFamilyRepository FamilyRepository,
        string SourceContentHash,
        Guid HouseholdId)
    {
        // Captures everything the handlers can write, as text, to compare before and after.
        public string Snapshot()
        {
            var dishes = SavedDishRepository.All
                .OrderBy(x => x.Id)
                .Select(x => x.ToString());
            var summaries = RecipeSummaryRepository.GetAllByHouseholdAsync(HouseholdId).GetAwaiter().GetResult()
                .Select(x => x.ToString());
            var ingredients = IngredientRepository.GetAllByHouseholdAsync(HouseholdId).GetAwaiter().GetResult()
                .Select(x => x.ToString());
            var instructions = CookingInstructionRepository.GetAllByHouseholdAsync(HouseholdId).GetAwaiter().GetResult()
                .Select(x => x.ToString());
            var variants = VariantRepository.All
                .OrderBy(x => x.SavedDishId)
                .Select(x => x.ToString());
            var families = FamilyRepository.GetAllAsync().GetAwaiter().GetResult()
                .OrderBy(x => x.FamilyId)
                .Select(x => x.ToString());

            return string.Join("|", dishes.Concat(summaries).Concat(ingredients).Concat(instructions).Concat(variants).Concat(families));
        }
    }
}
