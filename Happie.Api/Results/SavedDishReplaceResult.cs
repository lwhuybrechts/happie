using Happie.Api.Domain;

namespace Happie.Api.Results;

/// <summary>Result returned by a replace saved dish content operation.</summary>
public record SavedDishReplaceResult(
    SavedDishReplaceOutcome Outcome,
    SavedDish? SavedDish = null
);
