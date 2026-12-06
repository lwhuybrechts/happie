namespace Happie.Api.Results;

/// <summary>Outcome of a guest add or update operation.</summary>
public enum GuestOutcome
{
    /// <summary>The operation succeeded.</summary>
    Success,
    /// <summary>The guest was not found, has been deleted, or is not a guest.</summary>
    NotFound,
    /// <summary>The request contained invalid data.</summary>
    ValidationError,
    /// <summary>The requested color is already in use by another active person.</summary>
    ColorConflict,
}
