using Happie.Shared.Contracts;

namespace Happie.Api.Handlers;

/// <summary>Handles reading and updating the push notification preferences of a person.</summary>
public interface INotificationPreferencesHandler
{
    /// <summary>Gets the preferences of a person with defaults filled in, one entry per notification type.</summary>
    Task<NotificationPreferencesResponse> GetAsync(Guid householdId, Guid personId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Merges the listed types into the stored preferences and returns the full preferences.
    /// Returns null when the update is invalid: a duplicate type, an undefined type, a date scope on a nudge type, or a missing date scope on an automatic type.
    /// </summary>
    Task<NotificationPreferencesResponse?> UpdateAsync(
        Guid householdId,
        Guid personId,
        IReadOnlyList<NotificationTypePreferenceDto> types,
        CancellationToken cancellationToken = default);
}
