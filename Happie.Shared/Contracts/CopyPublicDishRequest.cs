using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace Happie.Shared.Contracts;

/// <summary>Request body for copying a public dish variant into the own household.</summary>
public record CopyPublicDishRequest(
    [property: JsonPropertyName("familyId")] Guid FamilyId,
    [property: JsonPropertyName("contentHash")]
    [property: Required(ErrorMessage = "Content hash is required.")]
    string ContentHash,
    [property: JsonPropertyName("description")]
    [property: MaxLength(100, ErrorMessage = "Description must be at most 100 characters.")]
    string? Description = null);
