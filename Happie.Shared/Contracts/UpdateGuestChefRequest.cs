using System.Text.Json.Serialization;

namespace Happie.Shared.Contracts;

/// <summary>Request body for updating a guest's chef status on a given day.</summary>
public record UpdateGuestChefRequest(
    [property: JsonPropertyName("isChef")] bool IsChef);
