namespace Happie.Api.Results;

/// <summary>Outcome of a publish or unpublish saved dish operation.</summary>
public enum SavedDishPublishOutcome
{
    /// <summary>The public flag was set successfully.</summary>
    Updated,

    /// <summary>The saved dish was not found.</summary>
    NotFound,

    /// <summary>A deleted saved dish cannot be published.</summary>
    ValidationError,
}
