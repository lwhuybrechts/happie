using Happie.Api.Domain;
using Happie.Api.Infrastructure.Entities;
using Happie.Api.Infrastructure.Mappers;

namespace Happie.Api.Infrastructure.Repositories;

/// <summary>Repository for notification preferences backed by Azure Table Storage.</summary>
public class NotificationPreferencesRepository : BaseRepository<NotificationPreferencesEntity>, INotificationPreferencesRepository
{
    private const string TableName = "NotificationPreferences";

    private readonly INotificationPreferencesMapper _mapper;

    /// <summary>Initializes a new instance of <see cref="NotificationPreferencesRepository"/>.</summary>
    public NotificationPreferencesRepository(ITableStorageClient client, INotificationPreferencesMapper mapper) : base(client, TableName)
    {
        _mapper = mapper;
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<NotificationPreferences>> GetAllAsync(Guid householdId, CancellationToken cancellationToken = default)
    {
        var entities = await QueryByPartitionAsync(householdId.ToString(), cancellationToken);
        return entities.Select(x => _mapper.ToModel(householdId, x)).ToList();
    }

    /// <inheritdoc/>
    public async Task<NotificationPreferences?> GetAsync(Guid householdId, Guid personId, CancellationToken cancellationToken = default)
    {
        var entity = await GetAsync(householdId.ToString(), personId.ToString(), cancellationToken);
        return entity is null ? null : _mapper.ToModel(householdId, entity);
    }

    /// <inheritdoc/>
    public Task UpsertAsync(NotificationPreferences preferences, CancellationToken cancellationToken = default) =>
        UpsertAsync(_mapper.ToEntity(preferences), cancellationToken);

    /// <inheritdoc/>
    public Task DeleteAsync(Guid householdId, Guid personId, CancellationToken cancellationToken = default) =>
        DeleteAsync(householdId.ToString(), personId.ToString(), cancellationToken);
}
