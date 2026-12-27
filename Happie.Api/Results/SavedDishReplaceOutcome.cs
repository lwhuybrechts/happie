namespace Happie.Api.Results;

/// <summary>Outcome of a replace saved dish content operation.</summary>
public enum SavedDishReplaceOutcome
{
    /// <summary>The content was replaced.</summary>
    Replaced,

    /// <summary>The target dish is missing or deleted, or the requested variant is no longer available.</summary>
    NotFound,

    /// <summary>Another dish of the household already has the description of the variant.</summary>
    AlreadyExists,
}
