using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;
using Happie.Web.Domain;

namespace Happie.Web.Tests.Domain;

/// <summary>Property-based tests for <see cref="WordDiffer"/>.</summary>
public class WordDifferPropertyTests
{
    private static readonly string[] Vocabulary = ["a", "b", "c", "d", "tomato", "rice", "x1"];

    private static readonly string[] Separators = [" ", "  ", "\t", "\n", " \r\n "];

    // Feature: public-dishes, Property 12: Word diff reconstructs both sides
    /// <summary>
    /// For any two texts, joining the unchanged and removed tokens gives the whitespace-split tokens
    /// of the first text, joining the unchanged and added tokens gives those of the second text, and
    /// the unchanged token count equals the length of the longest common subsequence.
    /// **Validates: Requirements 5.11, 7.7**
    /// </summary>
    [Property(MaxTest = 100)]
    public Property Diff_AnyTwoTexts_ReconstructsBothSides()
    {
        return Prop.ForAll(
            SeedArb(),
            SeedArb(),
            (firstSeed, secondSeed) =>
            {
                // Arrange.
                var first = CreateText(firstSeed);
                var second = CreateText(secondSeed);
                var firstTokens = Split(first);
                var secondTokens = Split(second);

                // Act.
                var result = WordDiffer.Diff(first, second);

                // Assert.
                var firstKinds = result.First.Select(x => x.Kind);
                var secondKinds = result.Second.Select(x => x.Kind);
                var unchangedCount = result.First.Count(x => x.Kind == WordDiffKind.Unchanged);
                var secondUnchangedCount = result.Second.Count(x => x.Kind == WordDiffKind.Unchanged);

                var firstReconstructed = result.First.Select(x => x.Text).SequenceEqual(firstTokens);
                var secondReconstructed = result.Second.Select(x => x.Text).SequenceEqual(secondTokens);
                var kindsValid = !firstKinds.Contains(WordDiffKind.Added)
                    && !secondKinds.Contains(WordDiffKind.Removed);
                var lcsLength = LongestCommonSubsequenceLength(firstTokens, secondTokens);
                var lcsMatches = unchangedCount == lcsLength && secondUnchangedCount == lcsLength;

                return (firstReconstructed && secondReconstructed && kindsValid && lcsMatches)
                    .Label($"first='{first}', second='{second}', lcs={lcsLength}, unchanged={unchangedCount}/{secondUnchangedCount}");
            });
    }

    // Feature: public-dishes, Property 12: Word diff reconstructs both sides
    /// <summary>
    /// The diff of a text with itself has no added or removed tokens.
    /// **Validates: Requirements 5.11, 7.7**
    /// </summary>
    [Property(MaxTest = 100)]
    public Property Diff_TextWithItself_HasNoAddedOrRemovedTokens()
    {
        return Prop.ForAll(
            SeedArb(),
            seed =>
            {
                // Arrange.
                var text = CreateText(seed);

                // Act.
                var result = WordDiffer.Diff(text, text);

                // Assert.
                var allUnchanged = result.First.Concat(result.Second).All(x => x.Kind == WordDiffKind.Unchanged);
                return allUnchanged.Label($"text='{text}'");
            });
    }

    private static Arbitrary<int> SeedArb() => Arb.From(Gen.Choose(0, int.MaxValue - 1));

    private static string[] Split(string text) =>
        text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

    private static int LongestCommonSubsequenceLength(string[] first, string[] second)
    {
        var lengths = new int[first.Length + 1, second.Length + 1];
        for (var i = 1; i <= first.Length; i++)
        {
            for (var j = 1; j <= second.Length; j++)
            {
                lengths[i, j] = first[i - 1] == second[j - 1]
                    ? lengths[i - 1, j - 1] + 1
                    : Math.Max(lengths[i - 1, j], lengths[i, j - 1]);
            }
        }

        return lengths[first.Length, second.Length];
    }

    private static string CreateText(int seed)
    {
        // Between 0 and 12 tokens from a small vocabulary, so both texts share tokens often.
        var random = new Random(seed);
        var count = random.Next(0, 13);
        var text = random.Next(3) == 0 ? Separators[random.Next(Separators.Length)] : string.Empty;
        for (var index = 0; index < count; index++)
        {
            if (index > 0)
                text += Separators[random.Next(Separators.Length)];

            text += Vocabulary[random.Next(Vocabulary.Length)];
        }

        return text;
    }
}
