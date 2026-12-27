namespace Happie.Api.Domain;

/// <summary>A group of public dish variants that share a family, as listed in the public dishes index.</summary>
public record PublicDishFamily(
    Guid FamilyId,
    string Description,
    int HouseholdCount,
    DateTimeOffset LastChangedAt);
