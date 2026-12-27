using Happie.Api.Domain;
using Happie.Api.Infrastructure.Repositories;

namespace Happie.Api.Tests.Fakes;

/// <summary>In-memory ingredient repository for property tests.</summary>
public class FakeIngredientRepository : IIngredientRepository
{
    private readonly object _lock = new();

    private readonly Dictionary<(Guid HouseholdId, Guid SavedDishId, Guid IngredientId), Ingredient> _items = new();

    /// <inheritdoc/>
    public Task<IReadOnlyList<Ingredient>> GetAllAsync(Guid householdId, Guid savedDishId, CancellationToken cancellationToken = default)
    {
        lock (_lock)
        {
            IReadOnlyList<Ingredient> result = _items.Values
                .Where(x => x.HouseholdId == householdId && x.SavedDishId == savedDishId)
                .OrderBy(x => x.SortOrder)
                .ToList();
            return Task.FromResult(result);
        }
    }

    /// <inheritdoc/>
    public Task<IReadOnlyList<Ingredient>> GetAllByHouseholdAsync(Guid householdId, CancellationToken cancellationToken = default)
    {
        lock (_lock)
        {
            IReadOnlyList<Ingredient> result = _items.Values.Where(x => x.HouseholdId == householdId).ToList();
            return Task.FromResult(result);
        }
    }

    /// <inheritdoc/>
    public Task UpsertAsync(Ingredient ingredient, CancellationToken cancellationToken = default)
    {
        lock (_lock)
            _items[(ingredient.HouseholdId, ingredient.SavedDishId, ingredient.Id)] = ingredient;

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
    public Task BatchUpsertAsync(IReadOnlyList<Ingredient> ingredients, CancellationToken cancellationToken = default)
    {
        lock (_lock)
        {
            foreach (var ingredient in ingredients)
                _items[(ingredient.HouseholdId, ingredient.SavedDishId, ingredient.Id)] = ingredient;
        }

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
