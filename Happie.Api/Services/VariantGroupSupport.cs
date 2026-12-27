using Happie.Api.Domain;
using Happie.Api.Infrastructure.Repositories;
using Happie.Api.Results;

namespace Happie.Api.Services;

/// <summary>Shared logic to load the content of variant groups and to resolve a variant of another household.</summary>
public static class VariantGroupSupport
{
    /// <summary>
    /// Loads the content of every group from the most recently changed row of that group, in parallel.
    /// A group whose source changed or disappeared since the index was written is left out.
    /// </summary>
    public static async Task<IReadOnlyList<PublicDishVariantGroupEntry>> LoadGroupEntriesAsync(
        IDishContentLoader contentLoader,
        IReadOnlyList<PublicDishVariant> rows,
        IReadOnlyList<VariantGroup> groups,
        CancellationToken cancellationToken)
    {
        var loadTasks = groups
            .Select(x => LoadGroupAsync(contentLoader, x, rows, cancellationToken))
            .ToList();
        var entries = await Task.WhenAll(loadTasks);

        return entries
            .Where(x => x is not null)
            .Select(x => x!)
            .ToList();
    }

    /// <summary>
    /// Picks the most recently changed row with the requested hash from other households, loads its content again,
    /// and verifies that the source is still public, not deleted, and unchanged. Returns null when it is not.
    /// </summary>
    public static async Task<ResolvedVariantSource?> ResolveSourceAsync(
        IPublicDishVariantRepository variantRepository,
        ISavedDishRepository savedDishRepository,
        IDishContentLoader contentLoader,
        Guid householdId,
        Guid familyId,
        string contentHash,
        CancellationToken cancellationToken)
    {
        var rows = await variantRepository.GetByFamilyAsync(familyId, cancellationToken);
        var source = rows
            .Where(x => x.HouseholdId != householdId && x.ContentHash == contentHash)
            .OrderByDescending(x => x.ChangedAt)
            .ThenBy(x => x.HouseholdId)
            .ThenBy(x => x.SavedDishId)
            .FirstOrDefault();
        if (source is null)
            return null;

        var sourceDish = await savedDishRepository.GetAsync(source.HouseholdId, source.SavedDishId, cancellationToken);
        if (sourceDish is null || !sourceDish.IsPublic || sourceDish.IsDeleted)
            return null;

        var content = await contentLoader.LoadAsync(source.HouseholdId, source.SavedDishId, cancellationToken);
        if (content is null || DishContentHasher.Compute(content) != contentHash)
            return null;

        return new ResolvedVariantSource(source, content);
    }

    // Loads the content of the most recently changed row of the group, or null when the content is gone.
    private static async Task<PublicDishVariantGroupEntry?> LoadGroupAsync(
        IDishContentLoader contentLoader,
        VariantGroup group,
        IReadOnlyList<PublicDishVariant> rows,
        CancellationToken cancellationToken)
    {
        var row = rows
            .Where(x => x.ContentHash == group.ContentHash)
            .OrderByDescending(x => x.ChangedAt)
            .ThenBy(x => x.HouseholdId)
            .ThenBy(x => x.SavedDishId)
            .First();

        var content = await contentLoader.LoadAsync(row.HouseholdId, row.SavedDishId, cancellationToken);
        return content is null ? null : new PublicDishVariantGroupEntry(group, content);
    }
}
