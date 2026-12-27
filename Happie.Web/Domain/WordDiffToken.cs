namespace Happie.Web.Domain;

/// <summary>A whitespace-delimited token of a word diff with its change kind.</summary>
public sealed record WordDiffToken(string Text, WordDiffKind Kind);
