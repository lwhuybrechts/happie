using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace Happie.Shared.Contracts;

/// <summary>Request body for replacing the content of a saved dish with a variant of another household.</summary>
public record ReplaceSavedDishContentRequest(
    [property: JsonPropertyName("familyId")] Guid FamilyId,
    [property: JsonPropertyName("contentHash")]
    [property: Required(ErrorMessage = "Content hash is required.")]
    string ContentHash);
