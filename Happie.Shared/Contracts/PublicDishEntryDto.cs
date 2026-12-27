using System.Text.Json.Serialization;

namespace Happie.Shared.Contracts;

/// <summary>One public dish family in the public dishes list.</summary>
public record PublicDishEntryDto(
    [property: JsonPropertyName("familyId")] Guid FamilyId,
    [property: JsonPropertyName("description")] string Description,
    [property: JsonPropertyName("householdCount")] int HouseholdCount,
    [property: JsonPropertyName("lastChangedAt")] DateTimeOffset LastChangedAt);
