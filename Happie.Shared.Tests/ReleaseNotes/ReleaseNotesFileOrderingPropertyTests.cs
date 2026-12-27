using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;
using Happie.Shared.ReleaseNotes;

namespace Happie.Shared.Tests.ReleaseNotes;

/// <summary>Property-based tests for <see cref="ReleaseNotesFile.GetOrderedReleases"/>.</summary>
public class ReleaseNotesFileOrderingPropertyTests
{
    // Feature: release-notes, Property 2: Releases are ordered by descending numeric version
    /// <summary>
    /// For any list of release entries, GetOrderedReleases returns the same entries as a permutation
    /// in descending order of the numeric version, so 1.0.10 comes before 1.0.9.
    /// **Validates: Requirements 2.1**
    /// </summary>
    [Property(MaxTest = 100)]
    public Property GetOrderedReleases_AnyReleases_ReturnsPermutationInDescendingNumericOrder()
    {
        return Prop.ForAll(
            SeedArb(),
            seed =>
            {
                // Arrange.
                var releases = CreateReleases(seed);
                var sut = new ReleaseNotesFile([], releases);

                // Act.
                var result = sut.GetOrderedReleases();

                // Assert.
                var isPermutation = result.Count == releases.Count
                    && releases.All(x => result.Count(y => ReferenceEquals(x, y)) == 1);
                var versions = result.Select(x => Version.Parse(x.Version)).ToList();
                var isDescending = versions.Zip(versions.Skip(1)).All(x => x.First >= x.Second);

                return (isPermutation && isDescending)
                    .Label($"input=[{string.Join(", ", releases.Select(x => x.Version))}], output=[{string.Join(", ", result.Select(x => x.Version))}]");
            });
    }

    // Feature: release-notes, Property 2: Releases are ordered by descending numeric version
    /// <summary>
    /// A version with a larger numeric part comes first, even when it sorts lower as text.
    /// **Validates: Requirements 2.1**
    /// </summary>
    [Fact]
    public void GetOrderedReleases_TenAndNine_PutsTenFirst()
    {
        // Arrange.
        var sut = new ReleaseNotesFile([], [CreateRelease("1.0.9"), CreateRelease("1.0.10")]);

        // Act.
        var result = sut.GetOrderedReleases();

        // Assert.
        Assert.Equal(["1.0.10", "1.0.9"], result.Select(x => x.Version));
    }

    private static Arbitrary<int> SeedArb() => Arb.From(Gen.Choose(0, int.MaxValue - 1));

    private static List<ReleaseNoteEntry> CreateReleases(int seed)
    {
        // Between 0 and 15 entries. Numeric parts go up to 120, and the small ranges make equal prefixes and equal versions likely.
        var random = new Random(seed);
        var count = random.Next(0, 16);
        var releases = new List<ReleaseNoteEntry>();
        for (var index = 0; index < count; index++)
        {
            var parts = new List<int>
            {
                random.Next(0, 3),
                random.Next(0, 3) == 0 ? random.Next(0, 121) : random.Next(0, 13),
                random.Next(0, 3) == 0 ? random.Next(0, 121) : random.Next(0, 13),
            };

            if (random.Next(4) == 0)
                parts.Add(random.Next(0, 121));

            releases.Add(CreateRelease(string.Join('.', parts)));
        }

        return releases;
    }

    private static ReleaseNoteEntry CreateRelease(string version) =>
        new(version, "2025-01-01", [new LocalizedNote("Nl", "En")]);
}
