using Happie.Api.Domain;
using Happie.Api.Infrastructure.Repositories;

namespace Happie.Api.Tests.Fakes;

/// <summary>In-memory saved dish repository for property tests.</summary>
public class FakeSavedDishRepository : ISavedDishRepository
{
    private readonly object _lock = new();

    private readonly Dictionary<(Guid HouseholdId, Guid SavedDishId), SavedDish> _items = new();

    /// <summary>Gets a copy of every stored saved dish across all households.</summary>
    public IReadOnlyList<SavedDish> All
    {
        get
        {
            lock (_lock)
                return _items.Values.ToList();
        }
    }

    /// <inheritdoc/>
    public Task<IReadOnlyList<SavedDish>> GetAllAsync(Guid householdId, CancellationToken cancellationToken = default)
    {
        lock (_lock)
        {
            IReadOnlyList<SavedDish> result = _items.Values.Where(x => x.HouseholdId == householdId).ToList();
            return Task.FromResult(result);
        }
    }

    /// <inheritdoc/>
    public Task<SavedDish?> GetAsync(Guid householdId, Guid savedDishId, CancellationToken cancellationToken = default)
    {
        lock (_lock)
            return Task.FromResult(_items.GetValueOrDefault((householdId, savedDishId)));
    }

    /// <inheritdoc/>
    public Task UpsertAsync(SavedDish savedDish, CancellationToken cancellationToken = default)
    {
        lock (_lock)
            _items[(savedDish.HouseholdId, savedDish.Id)] = savedDish;

        return Task.CompletedTask;
    }
}
