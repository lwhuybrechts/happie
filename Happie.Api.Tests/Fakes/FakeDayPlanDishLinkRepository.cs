using Happie.Api.Domain;
using Happie.Api.Infrastructure.Repositories;

namespace Happie.Api.Tests.Fakes;

/// <summary>In-memory day plan dish link repository for property tests.</summary>
public class FakeDayPlanDishLinkRepository : IDayPlanDishLinkRepository
{
    private readonly object _lock = new();

    private readonly Dictionary<(Guid HouseholdId, DateOnly Date, Guid SavedDishId), DayPlanDishLink> _items = new();

    /// <inheritdoc/>
    public Task<IReadOnlyList<DayPlanDishLink>> GetByDateAsync(Guid householdId, DateOnly date, CancellationToken cancellationToken = default)
    {
        lock (_lock)
        {
            IReadOnlyList<DayPlanDishLink> result = _items.Values
                .Where(x => x.HouseholdId == householdId && x.Date == date)
                .OrderBy(x => x.SortOrder)
                .ToList();
            return Task.FromResult(result);
        }
    }

    /// <inheritdoc/>
    public Task ReplaceAllAsync(Guid householdId, DateOnly date, IReadOnlyList<DayPlanDishLink> links, CancellationToken cancellationToken = default)
    {
        lock (_lock)
        {
            RemoveForDate(householdId, date);
            foreach (var link in links)
                _items[(link.HouseholdId, link.Date, link.SavedDishId)] = link;
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task DeleteAllAsync(Guid householdId, DateOnly date, CancellationToken cancellationToken = default)
    {
        lock (_lock)
            RemoveForDate(householdId, date);

        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task<IReadOnlyList<DayPlanDishLink>> GetAllByHouseholdAsync(Guid householdId, CancellationToken cancellationToken = default)
    {
        lock (_lock)
        {
            IReadOnlyList<DayPlanDishLink> result = _items.Values.Where(x => x.HouseholdId == householdId).ToList();
            return Task.FromResult(result);
        }
    }

    /// <inheritdoc/>
    public Task CreateAsync(DayPlanDishLink link, CancellationToken cancellationToken = default)
    {
        lock (_lock)
            _items[(link.HouseholdId, link.Date, link.SavedDishId)] = link;

        return Task.CompletedTask;
    }

    private void RemoveForDate(Guid householdId, DateOnly date)
    {
        var keys = _items.Keys.Where(x => x.HouseholdId == householdId && x.Date == date).ToList();
        foreach (var key in keys)
            _items.Remove(key);
    }
}
