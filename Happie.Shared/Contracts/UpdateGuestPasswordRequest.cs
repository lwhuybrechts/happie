using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace Happie.Shared.Contracts;

/// <summary>Request body for changing the password of a guest.</summary>
public record UpdateGuestPasswordRequest(
    [property: JsonPropertyName("password")]
    [property: Required(ErrorMessage = "Password is required.")]
    [property: MinLength(12, ErrorMessage = "Guest password must be at least 12 characters.")]
    string? Password);
