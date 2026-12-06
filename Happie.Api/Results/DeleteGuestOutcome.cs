namespace Happie.Api.Results;

/// <summary>Outcome of a delete guest operation.</summary>
public enum DeleteGuestOutcome
{
    /// <summary>The guest was deleted successfully (hard or soft).</summary>
    Success,
    /// <summary>The guest was not found, has already been deleted, or is not a guest.</summary>
    NotFound,
}
