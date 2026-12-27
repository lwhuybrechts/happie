using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;
using Happie.Api.Domain;
using Happie.Api.Services;
using Happie.Shared.Domain;

namespace Happie.Api.Tests.Services;

// Feature: public-dishes, Property 4: Content hash identity
/// <summary>Property-based tests for <see cref="DishContentHasher"/> identity.</summary>
public class DishContentHasherPropertyTests
{
    private const int MutationCount = 14;

    /// <summary>
    /// For any dish content, an independently built copy with the same values (entity IDs and ingredient
    /// checks are not part of the content) produces the same hash.
    /// Validates: Requirements 9.6
    /// </summary>
    [Property(MaxTest = 100)]
    public Property Compute_SameValues_ReturnsSameHash()
    {
        return Prop.ForAll(
            ContentArb(),
            content =>
            {
                // Arrange.
                var copy = content with
                {
                    Ingredients = content.Ingredients.Select(x => x with { }).ToList(),
                    Instructions = content.Instructions.ToList(),
                };

                // Act.
                var hash = DishContentHasher.Compute(content);
                var copyHash = DishContentHasher.Compute(copy);

                // Assert.
                return (hash == copyHash)
                    .Label($"Hash mismatch for equal content: {hash} and {copyHash}");
            });
    }

    /// <summary>
    /// For any dish content, surrounding whitespace on the summary, ingredient names, and instructions,
    /// and a blank summary instead of an absent one, do not change the hash.
    /// Validates: Requirements 9.6
    /// </summary>
    [Property(MaxTest = 100)]
    public Property Compute_SurroundingWhitespace_ReturnsSameHash()
    {
        return Prop.ForAll(
            ContentArb(),
            content =>
            {
                // Arrange.
                var padded = content with
                {
                    Summary = content.Summary is null ? "   " : $"  {content.Summary}\t",
                    Ingredients = content.Ingredients.Select(x => x with { Name = $" {x.Name}  " }).ToList(),
                    Instructions = content.Instructions.Select(x => $"\t{x} ").ToList(),
                };

                // Act.
                var hash = DishContentHasher.Compute(content);
                var paddedHash = DishContentHasher.Compute(padded);

                // Assert.
                return (hash == paddedHash)
                    .Label($"Hash mismatch for whitespace-padded content: {hash} and {paddedHash}");
            });
    }

    /// <summary>
    /// For any dish content, changing any one of the description, summary, duration, servings, an ingredient
    /// amount, unit, or name, an instruction, the order, or the number of ingredients or instructions changes the hash.
    /// Validates: Requirements 9.6
    /// </summary>
    [Property(MaxTest = 100)]
    public Property Compute_AnyValueDiffers_ReturnsDifferentHash()
    {
        var gen = ContentArb().Generator.SelectMany(content =>
            Gen.Choose(0, MutationCount - 1).Select(mutation => (content, mutation)));

        return Prop.ForAll(
            Arb.From(gen),
            input =>
            {
                // Arrange.
                var changed = Mutate(input.content, input.mutation);

                // Act.
                var hash = DishContentHasher.Compute(input.content);
                var changedHash = DishContentHasher.Compute(changed);

                // Assert.
                return (hash != changedHash)
                    .Label($"Hash equal after mutation {input.mutation}: {hash}");
            });
    }

    private static DishContent Mutate(DishContent content, int mutation) =>
        mutation switch
        {
            0 => content with { Description = content.Description + "x" },
            1 => content with { Summary = (content.Summary ?? string.Empty) + "x" },
            2 => content with { CookingDurationMinutes = (content.CookingDurationMinutes ?? 0) + 1 },
            3 => content with { Servings = (content.Servings ?? 0) + 1 },
            4 => content with { Ingredients = ReplaceFirst(content.Ingredients, x => x with { Amount = x.Amount + 1 }) },
            5 => content with
            {
                Ingredients = ReplaceFirst(
                    content.Ingredients,
                    x => x with { Unit = Enum.GetValues<UnitOfMeasurement>().First(unit => unit != x.Unit) }),
            },
            6 => content with { Ingredients = ReplaceFirst(content.Ingredients, x => x with { Name = x.Name + "x" }) },
            7 => content with { Instructions = ReplaceFirst(content.Instructions, x => x + "x") },
            8 => content with { Ingredients = content.Ingredients.Reverse().ToList() },
            9 => content with { Instructions = content.Instructions.Reverse().ToList() },
            10 => content with
            {
                Ingredients = content.Ingredients.Append(new DishContentIngredient(1, UnitOfMeasurement.None, "extra")).ToList(),
            },
            11 => content with { Instructions = content.Instructions.Append("extra").ToList() },
            12 => content with { Ingredients = content.Ingredients.Take(content.Ingredients.Count - 1).ToList() },
            13 => content with { Instructions = content.Instructions.Take(content.Instructions.Count - 1).ToList() },
            _ => throw new InvalidOperationException($"Unknown mutation {mutation}."),
        };

    private static List<T> ReplaceFirst<T>(IReadOnlyList<T> items, Func<T, T> replace) =>
        items.Select((x, index) => index == 0 ? replace(x) : x).ToList();

    private static Arbitrary<DishContent> ContentArb()
    {
        // Printable ASCII characters without whitespace, so trimming never alters generated text.
        var textGen = Gen.Choose(1, 20)
            .SelectMany(length => Gen.ListOf(Gen.Choose(33, 126).Select(x => (char)x), length)
                .Select(chars => new string(chars.ToArray())));

        var optionalSummaryGen = Gen.Elements(true, false)
            .SelectMany(hasValue => hasValue ? textGen.Select(x => (string?)x) : Gen.Constant((string?)null));

        var optionalNumberGen = Gen.Elements(true, false)
            .SelectMany(hasValue => hasValue ? Gen.Choose(1, 1000).Select(x => (int?)x) : Gen.Constant((int?)null));

        var unitGen = Gen.Elements(Enum.GetValues<UnitOfMeasurement>());
        var amountGen = Gen.Choose(0, 4000).Select(x => x / 4.0);

        // Names and instructions carry their position, so every item is distinct and reordering always changes them.
        var ingredientsGen = Gen.Choose(2, 4).SelectMany(count =>
            Gen.ListOf(amountGen.SelectMany(amount => unitGen.SelectMany(unit => textGen.Select(text => (amount, unit, text)))), count)
                .Select(items => (IReadOnlyList<DishContentIngredient>)items
                    .Select((x, index) => new DishContentIngredient(x.amount, x.unit, $"{index}-{x.text}"))
                    .ToList()));

        var instructionsGen = Gen.Choose(2, 4).SelectMany(count =>
            Gen.ListOf(textGen, count)
                .Select(items => (IReadOnlyList<string>)items
                    .Select((x, index) => $"{index}-{x}")
                    .ToList()));

        var gen = textGen.SelectMany(description =>
            optionalSummaryGen.SelectMany(summary =>
                optionalNumberGen.SelectMany(duration =>
                    optionalNumberGen.SelectMany(servings =>
                        ingredientsGen.SelectMany(ingredients =>
                            instructionsGen.Select(instructions =>
                                new DishContent(description, summary, duration, servings, ingredients, instructions)))))));

        return Arb.From(gen);
    }
}
