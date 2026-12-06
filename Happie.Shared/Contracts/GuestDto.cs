using System.Text.Json.Serialization;

namespace Happie.Shared.Contracts;

/// <summary>Guest profile data returned in responses.</summary>
public record GuestDto(
    [property: JsonPropertyName("id")] Guid Id,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("color")] string Color,
    [property: JsonPropertyName("hasPassword")] bool HasPassword,
    [property: JsonPropertyName("sortOrder")] int SortOrder = 0);
