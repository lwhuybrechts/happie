using Happie.Api.Domain;

namespace Happie.Api.Services;

/// <summary>Loads the content of a saved dish from the partitions of its household.</summary>
public interface IDishContentLoader
{
    /// <summary>Loads the ordered content of an existing dish, or returns null when the dish does not exist.</summary>
    /// <param name="householdId">The household that owns the dish.</param>
    /// <param name="savedDishId">The saved dish to load.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    Task<DishContent?> LoadAsync(Guid householdId, Guid savedDishId, CancellationToken cancellationToken = default);
}
