namespace Happie.Web.Domain;

/// <summary>Describes how a token of a word diff relates to the other text.</summary>
public enum WordDiffKind
{
    // The token occurs in both texts.
    Unchanged,

    // The token occurs only in the second text.
    Added,

    // The token occurs only in the first text.
    Removed,
}
