namespace Happie.Api.Domain;

/// <summary>The version of a public dish that one household has published in a family.</summary>
public record PublicDishVariant(
    Guid FamilyId,
    Guid HouseholdId,
    Guid SavedDishId,
    string Description,
    string ContentHash,
    DateTimeOffset ChangedAt,
    DateTimeOffset FamilyJoinedAt);
