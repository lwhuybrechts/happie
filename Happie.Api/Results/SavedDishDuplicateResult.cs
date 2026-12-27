using Happie.Api.Domain;

namespace Happie.Api.Results;

/// <summary>Result returned by a duplicate saved dish operation.</summary>
public record SavedDishDuplicateResult(
    SavedDishDuplicateOutcome Outcome,
    SavedDish? SavedDish = null
);
