namespace Happie.Api.Services;

/// <summary>Keeps the public dish index tables in sync with the saved dishes of the households.</summary>
public interface IPublicDishIndexUpdater
{
    /// <summary>
    /// Upserts or deletes the variant row of a dish and recomputes the family row from the variants partition.
    /// Does nothing for dishes without a family. Exceptions propagate to the caller.
    /// </summary>
    /// <param name="householdId">The household that owns the dish.</param>
    /// <param name="savedDishId">The saved dish whose index rows are refreshed.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    Task RefreshVariantAsync(Guid householdId, Guid savedDishId, CancellationToken cancellationToken = default);
}
