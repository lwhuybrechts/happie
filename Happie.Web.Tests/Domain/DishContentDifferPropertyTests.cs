using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;
using Happie.Shared.Contracts;
using Happie.Shared.Domain;
using Happie.Web.Domain;

namespace Happie.Web.Tests.Domain;

/// <summary>Property-based tests for <see cref="DishContentDiffer"/>.</summary>
public class DishContentDifferPropertyTests
{
    private static readonly string[] Descriptions = ["", "Pasta", "Pasta ", " pasta", "Soup\nwith bread", "Curry"];

    private static readonly string?[] Summaries = [null, "", "   ", "Quick", " Quick ", "Slow and tasty"];

    private static readonly string[] IngredientNames = ["Milk", "milk", "Rice", "rice ", " Tomato", "Onion", "Salt", "Pepper", "Basil"];

    private static readonly string[] InstructionTexts = ["Boil water", " Boil water ", "Add rice", "Stir", "Serve", "Chop onion", "Fry", "Season"];

    private static readonly double[] Amounts = [0, 1, 2.5, 100];

    private static readonly UnitOfMeasurement[] Units = [UnitOfMeasurement.None, UnitOfMeasurement.G, UnitOfMeasurement.Piece];

    private static readonly int?[] Numbers = [null, 1, 4, 30];

    // Feature: public-dishes, Property 13: Take-over convergence
    /// <summary>
    /// Applying every change of the diff in any order gives content that is equal to the other content once normalized.
    /// **Validates: Requirements 8.5**
    /// </summary>
    [Property(MaxTest = 100)]
    public Property Apply_AllChangesInAnyOrder_ConvergesToOtherContent()
    {
        return Prop.ForAll(
            SeedArb(),
            SeedArb(),
            SeedArb(),
            (ownSeed, otherSeed, orderSeed) =>
            {
                // Arrange.
                var own = CreateContent(ownSeed);
                var other = CreateContent(otherSeed);
                var changes = Shuffle(DishContentDiffer.Diff(own, other), orderSeed);

                // Act.
                var result = changes.Aggregate(own, DishContentDiffer.Apply);

                // Assert.
                return (Canonical(result) == Canonical(other))
                    .Label($"own={Canonical(own)}\nother={Canonical(other)}\nresult={Canonical(result)}\nchanges={string.Join(",", changes.Select(x => x.Kind))}");
            });
    }

    // Feature: public-dishes, Property 13: Take-over convergence
    /// <summary>
    /// Applying one change alters only the part of the content that the change describes.
    /// **Validates: Requirements 8.5**
    /// </summary>
    [Property(MaxTest = 100)]
    public Property Apply_SingleChange_AltersOnlyDescribedPart()
    {
        return Prop.ForAll(
            SeedArb(),
            SeedArb(),
            (ownSeed, otherSeed) =>
            {
                // Arrange.
                var own = CreateContent(ownSeed);
                var other = CreateContent(otherSeed);
                var changes = DishContentDiffer.Diff(own, other);

                // Act.
                var violations = changes
                    .Where(x => ChangedParts(own, DishContentDiffer.Apply(own, x)).Any(part => part != PartOf(x.Kind)))
                    .Select(x => x.Kind)
                    .ToList();

                // Assert.
                return (violations.Count == 0)
                    .Label($"own={Canonical(own)}\nother={Canonical(other)}\nviolations={string.Join(",", violations)}");
            });
    }

    // Feature: public-dishes, Property 13: Take-over convergence
    /// <summary>
    /// The diff of content with itself is empty, and applying a change a second time leaves the content unchanged.
    /// **Validates: Requirements 8.5**
    /// </summary>
    [Property(MaxTest = 100)]
    public Property Diff_SameContent_IsEmptyAndApplyIsIdempotent()
    {
        return Prop.ForAll(
            SeedArb(),
            SeedArb(),
            (ownSeed, otherSeed) =>
            {
                // Arrange.
                var own = CreateContent(ownSeed);
                var other = CreateContent(otherSeed);
                var changes = DishContentDiffer.Diff(own, other);

                // Act.
                var selfDiff = DishContentDiffer.Diff(own, own);
                var notIdempotent = changes
                    .Where(x => Canonical(DishContentDiffer.Apply(DishContentDiffer.Apply(own, x), x)) != Canonical(DishContentDiffer.Apply(own, x)))
                    .Select(x => x.Kind)
                    .ToList();

                // Assert.
                return (selfDiff.Count == 0 && notIdempotent.Count == 0)
                    .Label($"own={Canonical(own)}\nother={Canonical(other)}\nselfDiff={selfDiff.Count}\nnotIdempotent={string.Join(",", notIdempotent)}");
            });
    }

    private static Arbitrary<int> SeedArb() => Arb.From(Gen.Choose(0, int.MaxValue - 1));

    private static string PartOf(DishChangeKind kind) => kind switch
    {
        DishChangeKind.Description => "description",
        DishChangeKind.Summary => "summary",
        DishChangeKind.Duration => "duration",
        DishChangeKind.Servings => "servings",
        DishChangeKind.IngredientAdded or DishChangeKind.IngredientRemoved or DishChangeKind.IngredientChanged or DishChangeKind.IngredientOrder => "ingredients",
        DishChangeKind.InstructionAdded or DishChangeKind.InstructionRemoved or DishChangeKind.InstructionChanged or DishChangeKind.InstructionOrder => "instructions",
        _ => throw new InvalidOperationException($"Unhandled dish change kind: {kind}.")
    };

    private static List<string> ChangedParts(DishContentDto before, DishContentDto after)
    {
        var parts = new List<string>();
        if (before.Description != after.Description)
            parts.Add("description");
        if (NormalizeSummary(before.Summary) != NormalizeSummary(after.Summary))
            parts.Add("summary");
        if (before.CookingDurationMinutes != after.CookingDurationMinutes)
            parts.Add("duration");
        if (before.Servings != after.Servings)
            parts.Add("servings");
        if (CanonicalIngredients(before) != CanonicalIngredients(after))
            parts.Add("ingredients");
        if (CanonicalInstructions(before) != CanonicalInstructions(after))
            parts.Add("instructions");
        return parts;
    }

    private static string Canonical(DishContentDto content) =>
        $"[{content.Description}]|[{NormalizeSummary(content.Summary)}]|{content.CookingDurationMinutes}|{content.Servings}|{CanonicalIngredients(content)}|{CanonicalInstructions(content)}";

    private static string CanonicalIngredients(DishContentDto content) =>
        string.Join(";", content.Ingredients.Select(x => $"{x.Amount:R} {(int)x.Unit} [{x.Name.Trim()}]"));

    private static string CanonicalInstructions(DishContentDto content) =>
        string.Join(";", content.Instructions.Select(x => $"[{x.Trim()}]"));

    private static string? NormalizeSummary(string? summary)
    {
        var trimmed = summary?.Trim();
        return string.IsNullOrEmpty(trimmed) ? null : trimmed;
    }

    private static List<DishChange> Shuffle(IReadOnlyList<DishChange> changes, int seed)
    {
        var random = new Random(seed);
        return changes.OrderBy(x => random.Next()).ToList();
    }

    private static DishContentDto CreateContent(int seed)
    {
        var random = new Random(seed);

        // Ingredients are unique by case-insensitive trimmed name, instructions by trimmed text.
        var ingredients = IngredientNames
            .OrderBy(x => random.Next())
            .DistinctBy(x => x.Trim().ToLowerInvariant())
            .Take(random.Next(0, 7))
            .Select(x => new DishContentIngredientDto(
                Amounts[random.Next(Amounts.Length)],
                Units[random.Next(Units.Length)],
                x))
            .ToList();
        var instructions = InstructionTexts
            .OrderBy(x => random.Next())
            .DistinctBy(x => x.Trim())
            .Take(random.Next(0, 7))
            .ToList();

        return new DishContentDto(
            Descriptions[random.Next(Descriptions.Length)],
            Summaries[random.Next(Summaries.Length)],
            Numbers[random.Next(Numbers.Length)],
            Numbers[random.Next(Numbers.Length)],
            ingredients,
            instructions);
    }
}
