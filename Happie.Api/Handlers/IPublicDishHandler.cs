using Happie.Api.Results;

namespace Happie.Api.Handlers;

/// <summary>Handles reading and copying the public dishes of other households.</summary>
public interface IPublicDishHandler
{
    /// <summary>
    /// Gets a page of the public families in which the household has no active dish, ordered by household count and last change.
    /// </summary>
    /// <param name="householdId">The requesting household.</param>
    /// <param name="search">An optional case-insensitive text the description must contain.</param>
    /// <param name="pageSize">The maximum number of items on the page.</param>
    /// <param name="pageToken">The opaque token of the page, or null for the first page.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    Task<PublicDishPageResult> GetPublicDishesAsync(Guid householdId, string? search, int pageSize, string? pageToken, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets the variant groups of a family, using only the visible variants of other households, with their content.
    /// Returns null when no group of another household is left.
    /// </summary>
    /// <param name="householdId">The requesting household.</param>
    /// <param name="familyId">The dish family.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    Task<PublicDishVariantsResult?> GetVariantsAsync(Guid householdId, Guid familyId, CancellationToken cancellationToken = default);

    /// <summary>Copies a visible variant of another household into the requesting household.</summary>
    /// <param name="householdId">The receiving household.</param>
    /// <param name="familyId">The dish family of the source.</param>
    /// <param name="contentHash">The content hash of the variant group to copy.</param>
    /// <param name="description">An optional replacement description.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    Task<PublicDishCopyResult> CopyAsync(Guid householdId, Guid familyId, string contentHash, string? description, CancellationToken cancellationToken = default);
}
