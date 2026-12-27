namespace Happie.Api.Results;

/// <summary>Outcome of copying a public dish.</summary>
public enum PublicDishCopyOutcome
{
    /// <summary>The copy was created.</summary>
    Created,

    /// <summary>The requested variant is not visible, not found, belongs to the household, or its content changed.</summary>
    NotFound,

    /// <summary>A dish with the resulting description already exists in the household.</summary>
    AlreadyExists,

    /// <summary>The replacement description is invalid.</summary>
    ValidationError,
}
