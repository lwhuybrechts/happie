using Happie.Api.Domain;
using Happie.Api.Infrastructure.Repositories;

namespace Happie.Api.Tests.Fakes;

/// <summary>In-memory ingredient check repository for property tests.</summary>
public class FakeIngredientCheckRepository : IIngredientCheckRepository
{
    private readonly object _lock = new();

    private readonly Dictionary<(Guid HouseholdId, Guid SavedDishId, Guid IngredientId), IngredientCheck> _items = new();

    /// <inheritdoc/>
    public Task<IReadOnlyList<IngredientCheck>> GetAllAsync(Guid householdId, Guid savedDishId, CancellationToken cancellationToken = default)
    {
        lock (_lock)
        {
            IReadOnlyList<IngredientCheck> result = _items.Values
                .Where(x => x.HouseholdId == householdId && x.SavedDishId == savedDishId)
                .ToList();
            return Task.FromResult(result);
        }
    }

    /// <inheritdoc/>
    public Task UpsertAsync(IngredientCheck check, CancellationToken cancellationToken = default)
    {
        lock (_lock)
            _items[(check.HouseholdId, check.SavedDishId, check.IngredientId)] = check;

        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task DeleteAsync(Guid householdId, Guid savedDishId, Guid ingredientId, CancellationToken cancellationToken = default)
    {
        lock (_lock)
            _items.Remove((householdId, savedDishId, ingredientId));

        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task BatchDeleteAsync(Guid householdId, IReadOnlyList<(Guid SavedDishId, Guid IngredientId)> keys, CancellationToken cancellationToken = default)
    {
        lock (_lock)
        {
            foreach (var key in keys)
                _items.Remove((householdId, key.SavedDishId, key.IngredientId));
        }

        return Task.CompletedTask;
    }
}
