namespace Happie.Web.Domain;

/// <summary>Computes a longest-common-subsequence diff between two texts on whitespace tokens.</summary>
public static class WordDiffer
{
    /// <summary>
    /// Splits both texts on whitespace and marks each token as unchanged, removed (first text only),
    /// or added (second text only). Joining the unchanged and removed tokens of the result gives the
    /// first text, and joining the unchanged and added tokens gives the second text, both with single
    /// spaces between tokens.
    /// </summary>
    public static WordDiffResult Diff(string? first, string? second)
    {
        var firstTokens = Tokenize(first);
        var secondTokens = Tokenize(second);

        // Longest common subsequence lengths of the suffixes starting at each index pair.
        var lengths = new int[firstTokens.Length + 1, secondTokens.Length + 1];
        for (var i = firstTokens.Length - 1; i >= 0; i--)
        {
            for (var j = secondTokens.Length - 1; j >= 0; j--)
            {
                lengths[i, j] = firstTokens[i] == secondTokens[j]
                    ? lengths[i + 1, j + 1] + 1
                    : Math.Max(lengths[i + 1, j], lengths[i, j + 1]);
            }
        }

        var firstResult = new List<WordDiffToken>();
        var secondResult = new List<WordDiffToken>();
        var firstIndex = 0;
        var secondIndex = 0;
        while (firstIndex < firstTokens.Length && secondIndex < secondTokens.Length)
        {
            if (firstTokens[firstIndex] == secondTokens[secondIndex])
            {
                firstResult.Add(new WordDiffToken(firstTokens[firstIndex], WordDiffKind.Unchanged));
                secondResult.Add(new WordDiffToken(secondTokens[secondIndex], WordDiffKind.Unchanged));
                firstIndex++;
                secondIndex++;
            }
            else if (lengths[firstIndex + 1, secondIndex] >= lengths[firstIndex, secondIndex + 1])
            {
                firstResult.Add(new WordDiffToken(firstTokens[firstIndex], WordDiffKind.Removed));
                firstIndex++;
            }
            else
            {
                secondResult.Add(new WordDiffToken(secondTokens[secondIndex], WordDiffKind.Added));
                secondIndex++;
            }
        }

        for (; firstIndex < firstTokens.Length; firstIndex++)
            firstResult.Add(new WordDiffToken(firstTokens[firstIndex], WordDiffKind.Removed));

        for (; secondIndex < secondTokens.Length; secondIndex++)
            secondResult.Add(new WordDiffToken(secondTokens[secondIndex], WordDiffKind.Added));

        return new WordDiffResult(firstResult, secondResult);
    }

    private static string[] Tokenize(string? text) =>
        string.IsNullOrWhiteSpace(text)
            ? []
            : text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
}
