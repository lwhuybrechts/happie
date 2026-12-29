using Happie.Api.Infrastructure;
using Happie.Api.Infrastructure.Entities;
using Happie.Api.Infrastructure.Mappers;
using Happie.Api.Domain;
using Happie.Shared.Domain;

namespace Happie.Api.Infrastructure.Repositories;

/// <summary>Repository for push subscriptions backed by Azure Table Storage.</summary>
public class PushSubscriptionRepository : BaseRepository<PushSubscriptionEntity>, IPushSubscriptionRepository
{
    private const string TableName = "PushSubscriptions";

    private readonly IPushSubscriptionMapper _mapper;

    /// <summary>Initializes a new instance of <see cref="PushSubscriptionRepository"/>.</summary>
    public PushSubscriptionRepository(ITableStorageClient client, IPushSubscriptionMapper mapper) : base(client, TableName)
    {
        _mapper = mapper;
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<PushSubscription>> GetAllAsync(Guid householdId, CancellationToken cancellationToken = default)
    {
        var entities = await QueryByPartitionAsync(householdId.ToString(), cancellationToken);
        return entities.Select(x => _mapper.ToModel(householdId, x)).ToList();
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<PushSubscription>> GetByPersonAsync(Guid householdId, Guid personId, CancellationToken cancellationToken = default)
    {
        var subscriptions = await GetAllAsync(householdId, cancellationToken);
        return subscriptions.Where(x => x.HousemateId == personId).ToList();
    }

    /// <inheritdoc/>
    public async Task UpsertAsync(PushSubscription subscription, CancellationToken cancellationToken = default)
    {
        var entity = _mapper.ToEntity(subscription);
        await UpsertAsync(entity, cancellationToken);

        // Remove legacy rows (row key is a person id) that hold the same endpoint.
        var entities = await QueryByPartitionAsync(subscription.HouseholdId.ToString(), cancellationToken);
        var legacyRows = entities.Where(x => x.RowKey != entity.RowKey && x.Endpoint == subscription.Endpoint).ToList();

        foreach (var legacyRow in legacyRows)
            await DeleteAsync(legacyRow.PartitionKey, legacyRow.RowKey, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task DeleteByEndpointAsync(Guid householdId, Guid personId, string endpoint, CancellationToken cancellationToken = default)
    {
        var partitionKey = householdId.ToString();
        var rowKey = PushSubscriptionEntity.ComputeRowKey(endpoint);
        var entity = await GetAsync(partitionKey, rowKey, cancellationToken);

        if (entity is not null && _mapper.ToModel(householdId, entity).HousemateId == personId)
            await DeleteAsync(partitionKey, rowKey, cancellationToken);

        // The person's legacy row only counts when it holds the same endpoint.
        var legacyEntity = await GetAsync(partitionKey, personId.ToString(), cancellationToken);

        if (legacyEntity is not null && legacyEntity.Endpoint == endpoint)
            await DeleteAsync(partitionKey, legacyEntity.RowKey, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task DeleteAllByPersonAsync(Guid householdId, Guid personId, CancellationToken cancellationToken = default)
    {
        var entities = await QueryByPartitionAsync(householdId.ToString(), cancellationToken);
        var ownRows = entities.Where(x => _mapper.ToModel(householdId, x).HousemateId == personId).ToList();

        foreach (var ownRow in ownRows)
            await DeleteAsync(ownRow.PartitionKey, ownRow.RowKey, cancellationToken);
    }
}
