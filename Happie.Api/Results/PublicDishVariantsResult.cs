namespace Happie.Api.Results;

/// <summary>Result returned by the public dish variants operation.</summary>
public record PublicDishVariantsResult(
    Guid FamilyId,
    bool HasOwnVersion,
    IReadOnlyList<PublicDishVariantGroupEntry> Groups
);
