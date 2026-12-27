using Happie.Api.Domain;

namespace Happie.Api.Results;

/// <summary>Result returned by a publish or unpublish saved dish operation.</summary>
public record SavedDishPublishResult(
    SavedDishPublishOutcome Outcome,
    SavedDish? SavedDish = null
);
