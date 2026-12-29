using Happie.Api.Domain;
using Happie.Shared.Domain;

namespace Happie.Api.Infrastructure.Repositories;

/// <summary>Repository for push subscriptions. A person can have one subscription per device.</summary>
public interface IPushSubscriptionRepository
{
    /// <summary>Gets all push subscriptions for a household.</summary>
    Task<IReadOnlyList<PushSubscription>> GetAllAsync(Guid householdId, CancellationToken cancellationToken = default);

    /// <summary>Gets all push subscriptions of one person.</summary>
    Task<IReadOnlyList<PushSubscription>> GetByPersonAsync(Guid householdId, Guid personId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Upserts a push subscription keyed by its endpoint. A row of another person on the same endpoint is overwritten,
    /// and legacy rows with the same endpoint are removed.
    /// </summary>
    Task UpsertAsync(PushSubscription subscription, CancellationToken cancellationToken = default);

    /// <summary>Deletes the subscription with the given endpoint, only when it belongs to the given person.</summary>
    Task DeleteByEndpointAsync(Guid householdId, Guid personId, string endpoint, CancellationToken cancellationToken = default);

    /// <summary>Deletes all subscriptions of one person.</summary>
    Task DeleteAllByPersonAsync(Guid householdId, Guid personId, CancellationToken cancellationToken = default);
}
