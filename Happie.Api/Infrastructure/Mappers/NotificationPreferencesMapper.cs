using System.Globalization;
using Happie.Api.Domain;
using Happie.Api.Infrastructure.Entities;
using Happie.Shared.Domain;

namespace Happie.Api.Infrastructure.Mappers;

/// <summary>Maps between <see cref="NotificationPreferencesEntity"/> and <see cref="NotificationPreferences"/>.</summary>
public class NotificationPreferencesMapper : INotificationPreferencesMapper
{
    /// <inheritdoc/>
    public NotificationPreferences ToModel(Guid householdId, NotificationPreferencesEntity entity) =>
        new(
            householdId,
            Guid.Parse(entity.RowKey),
            ParseTypes(entity.DisabledTypes),
            ParseTypes(entity.FutureScopeTypes));

    /// <inheritdoc/>
    public NotificationPreferencesEntity ToEntity(NotificationPreferences preferences) =>
        new(preferences.HouseholdId, preferences.PersonId)
        {
            DisabledTypes = FormatTypes(preferences.DisabledTypes),
            FutureScopeTypes = FormatTypes(preferences.FutureScopeTypes)
        };

    // Parses comma-separated integers and ignores values that are not a known notification type.
    private static HashSet<NotificationType> ParseTypes(string value) =>
        value
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(x => int.TryParse(x, NumberStyles.None, CultureInfo.InvariantCulture, out var number) ? (int?)number : null)
            .Where(x => x is not null && Enum.IsDefined(typeof(NotificationType), x.Value))
            .Select(x => (NotificationType)x!.Value)
            .ToHashSet();

    // Formats the types as ascending comma-separated integers.
    private static string FormatTypes(IEnumerable<NotificationType> types) =>
        string.Join(',', types.Select(x => (int)x).Distinct().Order().Select(x => x.ToString(CultureInfo.InvariantCulture)));
}
