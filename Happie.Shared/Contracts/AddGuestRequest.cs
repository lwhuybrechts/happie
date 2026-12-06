using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace Happie.Shared.Contracts;

/// <summary>Request body for creating a guest profile.</summary>
public record AddGuestRequest(
    [property: JsonPropertyName("name")]
    [property: Required(ErrorMessage = "Name is required.")]
    string? Name,
    [property: JsonPropertyName("password")]
    [property: MinLength(12, ErrorMessage = "Guest password must be at least 12 characters.")]
    string? Password);
