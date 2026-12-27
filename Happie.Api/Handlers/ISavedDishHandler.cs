using Happie.Api.Domain;
using Happie.Api.Results;

namespace Happie.Api.Handlers;

/// <summary>Handles saved dish management operations.</summary>
public interface ISavedDishHandler
{
    /// <summary>Returns all active (non-deleted) saved dishes for the household, sorted alphabetically.</summary>
    Task<IReadOnlyList<SavedDish>> GetAllActiveAsync(Guid householdId, CancellationToken cancellationToken = default);

    /// <summary>Creates a new saved dish or reactivates a soft-deleted match.</summary>
    Task<SavedDishCreateResult> CreateAsync(Guid householdId, string description, CancellationToken cancellationToken = default);

    /// <summary>Updates the description of an existing saved dish.</summary>
    Task<SavedDishUpdateResult> UpdateAsync(Guid householdId, Guid savedDishId, string description, CancellationToken cancellationToken = default);

    /// <summary>Soft-deletes a saved dish.</summary>
    Task<SavedDishDeleteResult> DeleteAsync(Guid householdId, Guid savedDishId, CancellationToken cancellationToken = default);

    /// <summary>Publishes or unpublishes a saved dish and refreshes the public dish index.</summary>
    Task<SavedDishPublishResult> SetPublicAsync(Guid householdId, Guid savedDishId, bool isPublic, CancellationToken cancellationToken = default);

    /// <summary>Duplicates a saved dish with its content under a new description and links both dishes to one family.</summary>
    Task<SavedDishDuplicateResult> DuplicateAsync(Guid householdId, Guid sourceId, string description, CancellationToken cancellationToken = default);

    /// <summary>Returns the variant groups of other households for a dish with a family, or null when the dish is missing or has no family.</summary>
    Task<SavedDishOwnVariantsResult?> GetOwnVariantsAsync(Guid householdId, Guid savedDishId, CancellationToken cancellationToken = default);

    /// <summary>Replaces the description and recipe content of a dish with the variant of another household that has the given hash.</summary>
    Task<SavedDishReplaceResult> ReplaceContentAsync(Guid householdId, Guid savedDishId, Guid familyId, string contentHash, CancellationToken cancellationToken = default);

    /// <summary>Returns up to 5 recent custom dish descriptions that are not yet saved.</summary>
    Task<IReadOnlyList<string>> GetSuggestionsAsync(Guid householdId, CancellationToken cancellationToken = default);
}
