namespace Happie.Api.Results;

/// <summary>Result returned by the own variants operation. The household has a version by definition.</summary>
public record SavedDishOwnVariantsResult(
    Guid FamilyId,
    IReadOnlyList<SavedDishOwnVariantGroupEntry> Groups
);
