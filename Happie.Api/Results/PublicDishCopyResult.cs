using Happie.Api.Domain;

namespace Happie.Api.Results;

/// <summary>Result returned by a copy public dish operation.</summary>
public record PublicDishCopyResult(
    PublicDishCopyOutcome Outcome,
    SavedDish? SavedDish = null
);
