using System.Text.Json.Serialization;

namespace Happie.Shared.Contracts;

/// <summary>Request body for renaming a guest or changing a guest's color.</summary>
public record UpdateGuestRequest(
    [property: JsonPropertyName("name")] string? Name,
    [property: JsonPropertyName("color")] string? Color);
