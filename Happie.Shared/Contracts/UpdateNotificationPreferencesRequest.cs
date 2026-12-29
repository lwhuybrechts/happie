using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace Happie.Shared.Contracts;

/// <summary>Request body for the update notification preferences endpoint. Types that are not listed stay unchanged.</summary>
public record UpdateNotificationPreferencesRequest(
    [property: JsonPropertyName("types")]
    [property: Required(ErrorMessage = "Types are required.")]
    IReadOnlyList<NotificationTypePreferenceDto> Types);
