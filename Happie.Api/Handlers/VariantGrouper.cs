using Happie.Api.Domain;

namespace Happie.Api.Handlers;

/// <summary>Groups the variants of one dish family by content hash.</summary>
public static class VariantGrouper
{
    /// <summary>
    /// Returns the groups ordered by household count descending, then latest change descending.
    /// The version index is the rank of each group's earliest family join time among all groups.
    /// </summary>
    public static IReadOnlyList<VariantGroup> Group(IReadOnlyList<PublicDishVariant> rows)
    {
        var buckets = rows
            .GroupBy(x => x.ContentHash)
            .Select(x => new
            {
                ContentHash = x.Key,
                HouseholdCount = x.Select(y => y.HouseholdId).Distinct().Count(),
                Latest = x.OrderByDescending(y => y.ChangedAt).ThenBy(y => y.HouseholdId).ThenBy(y => y.SavedDishId).First(),
                EarliestJoinedAt = x.Min(y => y.FamilyJoinedAt)
            })
            .ToList();

        // Ranks by earliest join time, independent of the display order.
        var versionIndexByHash = buckets
            .OrderBy(x => x.EarliestJoinedAt)
            .ThenBy(x => x.ContentHash, StringComparer.Ordinal)
            .Select((x, index) => (x.ContentHash, index))
            .ToDictionary(x => x.ContentHash, x => x.index);

        var ordered = buckets
            .OrderByDescending(x => x.HouseholdCount)
            .ThenByDescending(x => x.Latest.ChangedAt)
            .ThenBy(x => x.ContentHash, StringComparer.Ordinal)
            .ToList();

        var isMostUsed = ordered.Count switch
        {
            0 => false,
            1 => ordered[0].HouseholdCount > 1,
            _ => ordered[0].HouseholdCount > ordered[1].HouseholdCount
        };

        return ordered
            .Select((x, index) => new VariantGroup(
                x.ContentHash,
                x.HouseholdCount,
                x.Latest.ChangedAt,
                x.Latest.Description,
                versionIndexByHash[x.ContentHash],
                index == 0 && isMostUsed))
            .ToList();
    }
}
