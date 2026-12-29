using Happie.Api.Domain;

namespace Happie.Api.Infrastructure.Repositories;

/// <summary>Repository for the push notification preferences of persons.</summary>
public interface INotificationPreferencesRepository
{
    /// <summary>Gets the stored preferences of every person in a household. Persons without a record are not included.</summary>
    Task<IReadOnlyList<NotificationPreferences>> GetAllAsync(Guid householdId, CancellationToken cancellationToken = default);

    /// <summary>Gets the stored preferences of one person, or null when there is no record.</summary>
    Task<NotificationPreferences?> GetAsync(Guid householdId, Guid personId, CancellationToken cancellationToken = default);

    /// <summary>Inserts or replaces the preferences of one person.</summary>
    Task UpsertAsync(NotificationPreferences preferences, CancellationToken cancellationToken = default);

    /// <summary>Deletes the preferences of one person. Succeeds when there is no record.</summary>
    Task DeleteAsync(Guid householdId, Guid personId, CancellationToken cancellationToken = default);
}
