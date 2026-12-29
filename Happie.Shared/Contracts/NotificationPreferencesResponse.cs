using System.Text.Json.Serialization;

namespace Happie.Shared.Contracts;

/// <summary>Response body with the notification preferences of the signed-in person, one entry per notification type.</summary>
public record NotificationPreferencesResponse(
    [property: JsonPropertyName("types")]
    IReadOnlyList<NotificationTypePreferenceDto> Types);
