using System.Text.Json.Serialization;

namespace Happie.Shared.Contracts;

/// <summary>Response returned by the dish variants endpoints.</summary>
public record DishVariantsResponse(
    [property: JsonPropertyName("familyId")] Guid FamilyId,
    [property: JsonPropertyName("hasOwnVersion")] bool HasOwnVersion,
    [property: JsonPropertyName("groups")] IReadOnlyList<DishVariantGroupDto> Groups);
