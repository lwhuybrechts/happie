using System.Text.Json.Serialization;
using Happie.Shared.Domain;
using Happie.Shared.Validation;

namespace Happie.Shared.Contracts;

/// <summary>The preference of one person for one notification type.</summary>
/// <param name="Type">The notification type.</param>
/// <param name="Enabled">Whether the person receives this type.</param>
/// <param name="DateScope">The date scope of an automatic type. Null for nudge types.</param>
public record NotificationTypePreferenceDto(
    [property: JsonPropertyName("type")]
    [property: ValidEnum(ErrorMessage = "Invalid notification type.")]
    NotificationType Type,
    [property: JsonPropertyName("enabled")]
    bool Enabled,
    [property: JsonPropertyName("dateScope")]
    DateScope? DateScope = null);
