using Happie.Api.Domain;
using Happie.Api.Infrastructure.Repositories;

namespace Happie.Api.Tests.Fakes;

/// <summary>In-memory recipe summary repository for property tests.</summary>
public class FakeRecipeSummaryRepository : IRecipeSummaryRepository
{
    private readonly object _lock = new();

    private readonly Dictionary<(Guid HouseholdId, Guid SavedDishId), RecipeSummary> _items = new();

    /// <inheritdoc/>
    public Task<RecipeSummary?> GetAsync(Guid householdId, Guid savedDishId, CancellationToken cancellationToken = default)
    {
        lock (_lock)
            return Task.FromResult(_items.GetValueOrDefault((householdId, savedDishId)));
    }

    /// <inheritdoc/>
    public Task<IReadOnlyList<RecipeSummary>> GetAllByHouseholdAsync(Guid householdId, CancellationToken cancellationToken = default)
    {
        lock (_lock)
        {
            IReadOnlyList<RecipeSummary> result = _items.Values.Where(x => x.HouseholdId == householdId).ToList();
            return Task.FromResult(result);
        }
    }

    /// <inheritdoc/>
    public Task UpsertAsync(RecipeSummary summary, CancellationToken cancellationToken = default)
    {
        lock (_lock)
            _items[(summary.HouseholdId, summary.SavedDishId)] = summary;

        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task DeleteAsync(Guid householdId, Guid savedDishId, CancellationToken cancellationToken = default)
    {
        lock (_lock)
            _items.Remove((householdId, savedDishId));

        return Task.CompletedTask;
    }
}
