namespace Happie.Api.Results;

/// <summary>Outcome of a duplicate saved dish operation.</summary>
public enum SavedDishDuplicateOutcome
{
    /// <summary>The duplicate was created.</summary>
    Created,

    /// <summary>The source saved dish was not found or is deleted.</summary>
    NotFound,

    /// <summary>A dish of the household already has this description.</summary>
    AlreadyExists,

    /// <summary>The description is empty, too long, or contains an ampersand.</summary>
    ValidationError,
}
