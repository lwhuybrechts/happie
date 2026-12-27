using System.Text.Json.Serialization;

namespace Happie.Shared.Contracts;

/// <summary>Response returned by GET /api/saved-dishes/public.</summary>
public record PublicDishPageResponse(
    [property: JsonPropertyName("items")] IReadOnlyList<PublicDishEntryDto> Items,
    [property: JsonPropertyName("nextPageToken")] string? NextPageToken);
