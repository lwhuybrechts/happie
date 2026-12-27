using Happie.Api.Domain;

namespace Happie.Api.Services;

/// <summary>Converts free-text dish records into saved dish links (retroactive conversion).</summary>
public interface ISavedDishRecordConverter
{
    /// <summary>Converts matching DishRecords to link the saved dish via the join table.</summary>
    /// <param name="householdId">The household that owns the dish records.</param>
    /// <param name="savedDish">The newly created or reactivated saved dish that must be among the matches.</param>
    /// <param name="allSavedDishes">All saved dishes of the household, including <paramref name="savedDish"/>, used for multi-part matching.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    Task ConvertMatchingDishRecordsAsync(Guid householdId, SavedDish savedDish, IReadOnlyList<SavedDish> allSavedDishes, CancellationToken cancellationToken = default);
}
