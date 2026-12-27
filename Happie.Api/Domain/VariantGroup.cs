namespace Happie.Api.Domain;

/// <summary>A set of public dish variants with the same content hash, presented as one card.</summary>
public record VariantGroup(
    string ContentHash,
    int HouseholdCount,
    DateTimeOffset LastChangedAt,
    string Description,
    int VersionIndex,
    bool IsMostUsed);
