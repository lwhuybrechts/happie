using Happie.Api.Domain;
using Happie.Api.Infrastructure.Entities;

namespace Happie.Api.Infrastructure.Mappers;

/// <summary>Maps between <see cref="NotificationPreferencesEntity"/> and <see cref="NotificationPreferences"/>.</summary>
public interface INotificationPreferencesMapper
{
    /// <summary>Maps an entity to the domain record. Unknown type numbers are ignored.</summary>
    NotificationPreferences ToModel(Guid householdId, NotificationPreferencesEntity entity);

    /// <summary>Maps a domain record to an entity.</summary>
    NotificationPreferencesEntity ToEntity(NotificationPreferences preferences);
}
