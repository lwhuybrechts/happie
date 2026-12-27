using Happie.Api.Domain;
using Happie.Api.Infrastructure.Repositories;

namespace Happie.Api.Tests.Fakes;

/// <summary>In-memory dish record repository for property tests.</summary>
public class FakeDishRepository : IDishRepository
{
    private readonly object _lock = new();

    private readonly Dictionary<(Guid HouseholdId, DateOnly Date), DishRecord> _items = new();

    /// <inheritdoc/>
    public Task<DishRecord?> GetAsync(Guid householdId, DateOnly date, CancellationToken cancellationToken = default)
    {
        lock (_lock)
            return Task.FromResult(_items.GetValueOrDefault((householdId, date)));
    }

    /// <inheritdoc/>
    public Task UpsertAsync(DishRecord record, CancellationToken cancellationToken = default)
    {
        lock (_lock)
            _items[(record.HouseholdId, record.Date)] = record;

        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task DeleteAsync(Guid householdId, DateOnly date, CancellationToken cancellationToken = default)
    {
        lock (_lock)
            _items.Remove((householdId, date));

        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task<IReadOnlyList<DishRecord>> GetAllByPartitionAsync(Guid householdId, CancellationToken cancellationToken = default)
    {
        lock (_lock)
        {
            IReadOnlyList<DishRecord> result = _items.Values.Where(x => x.HouseholdId == householdId).ToList();
            return Task.FromResult(result);
        }
    }
}
