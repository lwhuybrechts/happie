using System.Text.Json.Serialization;

namespace Happie.Shared.Contracts;

/// <summary>A group of households that share an identical version of a dish.</summary>
public record DishVariantGroupDto(
    [property: JsonPropertyName("contentHash")] string ContentHash,
    [property: JsonPropertyName("householdCount")] int HouseholdCount,
    [property: JsonPropertyName("lastChangedAt")] DateTimeOffset LastChangedAt,
    [property: JsonPropertyName("versionIndex")] int VersionIndex,
    [property: JsonPropertyName("isMostUsed")] bool IsMostUsed,
    [property: JsonPropertyName("differsFromOwn")] bool DiffersFromOwn,
    [property: JsonPropertyName("content")] DishContentDto Content);
