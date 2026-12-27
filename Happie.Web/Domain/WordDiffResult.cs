namespace Happie.Web.Domain;

/// <summary>
/// The word diff of two texts. <see cref="First"/> holds the unchanged and removed tokens, which
/// join to the first text. <see cref="Second"/> holds the unchanged and added tokens, which join
/// to the second text.
/// </summary>
public sealed record WordDiffResult(
    IReadOnlyList<WordDiffToken> First,
    IReadOnlyList<WordDiffToken> Second);
