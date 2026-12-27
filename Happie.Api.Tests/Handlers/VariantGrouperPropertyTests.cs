using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;
using Happie.Api.Domain;
using Happie.Api.Handlers;

namespace Happie.Api.Tests.Handlers;

// Feature: public-dishes, Property 8: Variant grouping and ordering
/// <summary>
/// For any set of variant rows of a family, the groups partition the rows, all rows in a group share one hash,
/// the household count equals the number of distinct households in the group, the groups are ordered by
/// household count descending then last change descending, and the version indexes are unique and ordered by
/// the earliest family join time of each group.
/// Validates: Requirements 5.3, 5.4, 5.6, 5.9
/// </summary>
public class VariantGrouperPropertyTests
{
    private static readonly Guid FamilyId = Guid.NewGuid();

    private static readonly DateTimeOffset BaseTime = new(2025, 1, 1, 0, 0, 0, TimeSpan.Zero);

    // Feature: public-dishes, Property 8: Variant grouping and ordering
    /// <summary>
    /// Groups partition the rows by hash, count distinct households, and carry the latest change of their rows.
    /// Validates: Requirements 5.3, 5.4
    /// </summary>
    [Property(MaxTest = 100)]
    public Property Group_AnyRows_PartitionsByHashWithDistinctHouseholdCounts()
    {
        return Prop.ForAll(
            VariantRowsArb(),
            rows =>
            {
                // Arrange.
                var expected = rows
                    .GroupBy(x => x.ContentHash)
                    .Select(x => (
                        Hash: x.Key,
                        Households: x.Select(y => y.HouseholdId).Distinct().Count(),
                        LastChangedAt: x.Max(y => y.ChangedAt)))
                    .OrderBy(x => x.Hash, StringComparer.Ordinal)
                    .ToList();

                // Act.
                var groups = VariantGrouper.Group(rows);

                // Assert.
                var actual = groups
                    .Select(x => (Hash: x.ContentHash, Households: x.HouseholdCount, x.LastChangedAt))
                    .OrderBy(x => x.Hash, StringComparer.Ordinal)
                    .ToList();

                return expected.SequenceEqual(actual)
                    .Label($"Expected groups {string.Join(", ", expected)} but got {string.Join(", ", actual)}");
            });
    }

    // Feature: public-dishes, Property 8: Variant grouping and ordering
    /// <summary>
    /// Groups are ordered by household count descending, then last change descending.
    /// Validates: Requirements 5.3
    /// </summary>
    [Property(MaxTest = 100)]
    public Property Group_AnyRows_OrdersByHouseholdCountThenLastChange()
    {
        return Prop.ForAll(
            VariantRowsArb(),
            rows =>
            {
                // Arrange.
                // Act.
                var groups = VariantGrouper.Group(rows);

                // Assert.
                var isOrdered = groups
                    .Zip(groups.Skip(1))
                    .All(x => x.First.HouseholdCount > x.Second.HouseholdCount
                        || (x.First.HouseholdCount == x.Second.HouseholdCount && x.First.LastChangedAt >= x.Second.LastChangedAt));

                return isOrdered.Label("Expected groups ordered by household count and last change, both descending");
            });
    }

    // Feature: public-dishes, Property 8: Variant grouping and ordering
    /// <summary>
    /// Version indexes are unique and ordered by the earliest family join time of each group.
    /// Validates: Requirements 5.6, 5.9
    /// </summary>
    [Property(MaxTest = 100)]
    public Property Group_AnyRows_AssignsUniqueVersionIndexesByEarliestJoin()
    {
        return Prop.ForAll(
            VariantRowsArb(),
            rows =>
            {
                // Arrange.
                var earliestJoinByHash = rows
                    .GroupBy(x => x.ContentHash)
                    .ToDictionary(x => x.Key, x => x.Min(y => y.FamilyJoinedAt));

                // Act.
                var groups = VariantGrouper.Group(rows);

                // Assert.
                var byVersion = groups.OrderBy(x => x.VersionIndex).ToList();
                var isUnique = byVersion.Select(x => x.VersionIndex).SequenceEqual(Enumerable.Range(0, groups.Count));
                var isOrdered = byVersion
                    .Zip(byVersion.Skip(1))
                    .All(x => earliestJoinByHash[x.First.ContentHash] <= earliestJoinByHash[x.Second.ContentHash]);

                return (isUnique && isOrdered)
                    .Label("Expected version indexes 0..n-1 ordered by earliest family join time");
            });
    }

    private static Arbitrary<List<PublicDishVariant>> VariantRowsArb()
    {
        var rowGen = Gen.Choose(0, 3)
            .SelectMany(householdIndex => Gen.Choose(0, 3)
                .SelectMany(hashIndex => Gen.Choose(0, 20)
                    .SelectMany(changedSeconds => Gen.Choose(0, 20)
                        .Select(joinedSeconds => new PublicDishVariant(
                            FamilyId,
                            CreateHouseholdId(householdIndex),
                            Guid.NewGuid(),
                            $"Dish {hashIndex}",
                            $"hash-{hashIndex}",
                            BaseTime.AddSeconds(changedSeconds),
                            BaseTime.AddSeconds(joinedSeconds))))));

        var gen = Gen.Choose(0, 12)
            .SelectMany(count => Gen.ArrayOf(rowGen, count))
            .Select(x => x.ToList());

        return Arb.From(gen);
    }

    private static Guid CreateHouseholdId(int index) =>
        new(index + 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
}
