using System.Text.Json.Serialization;

namespace Happie.Shared.Contracts;

/// <summary>Request body for publishing or unpublishing a saved dish.</summary>
public record SetSavedDishPublicRequest(
    [property: JsonPropertyName("isPublic")] bool IsPublic);
