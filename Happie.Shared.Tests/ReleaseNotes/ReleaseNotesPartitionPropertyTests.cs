using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;
using Happie.Shared.ReleaseNotes;

namespace Happie.Shared.Tests.ReleaseNotes;

/// <summary>Property-based tests for <see cref="ReleaseNotesFile.Partition"/>.</summary>
public class ReleaseNotesPartitionPropertyTests
{
    // Feature: whats-new, Property 10: Partition by version threshold
    /// <summary>
    /// For any file and parseable threshold, Partition returns two disjoint lists that together are a
    /// permutation of the releases. New entries have a version greater than the threshold, previous entries
    /// do not, and both lists are in descending numeric order.
    /// **Validates: Requirements 9.3, 9.4, 9.8**
    /// </summary>
    [Property(MaxTest = 100)]
    public Property Partition_ParseableThreshold_SplitsByThresholdInDescendingOrder()
    {
        return Prop.ForAll(
            ScenarioArb(),
            scenario =>
            {
                // Arrange.
                var (releases, sinceVersion) = scenario;
                var threshold = Version.Parse(sinceVersion);
                var sut = new ReleaseNotesFile([], releases);

                // Act.
                var result = sut.Partition(sinceVersion);

                // Assert.
                var combined = result.NewEntries.Concat(result.PreviousEntries).ToList();
                var isPermutation = combined.Count == releases.Count
                    && releases.All(x => combined.Count(y => ReferenceEquals(x, y)) == 1);
                var newIsGreater = result.NewEntries.All(x => Version.Parse(x.Version) > threshold);
                var previousIsNotGreater = result.PreviousEntries.All(x => Version.Parse(x.Version) <= threshold);

                return (isPermutation && newIsGreater && previousIsNotGreater
                        && IsDescending(result.NewEntries) && IsDescending(result.PreviousEntries))
                    .Label($"threshold={sinceVersion}, input=[{string.Join(", ", releases.Select(x => x.Version))}], new=[{string.Join(", ", result.NewEntries.Select(x => x.Version))}], previous=[{string.Join(", ", result.PreviousEntries.Select(x => x.Version))}]");
            });
    }

    // Feature: whats-new, Property 10: Partition by version threshold
    /// <summary>
    /// For any file and a threshold that does not parse, all entries are new, in descending numeric order,
    /// and no entry is previous.
    /// **Validates: Requirements 9.3, 9.4, 9.8**
    /// </summary>
    [Property(MaxTest = 100)]
    public Property Partition_UnparsableThreshold_PutsAllEntriesInNewEntries()
    {
        return Prop.ForAll(
            UnparsableScenarioArb(),
            scenario =>
            {
                // Arrange.
                var (releases, sinceVersion) = scenario;
                var sut = new ReleaseNotesFile([], releases);

                // Act.
                var result = sut.Partition(sinceVersion);

                // Assert.
                var isPermutation = result.NewEntries.Count == releases.Count
                    && releases.All(x => result.NewEntries.Count(y => ReferenceEquals(x, y)) == 1);

                return (isPermutation && result.PreviousEntries.Count == 0 && IsDescending(result.NewEntries))
                    .Label($"threshold='{sinceVersion}', input=[{string.Join(", ", releases.Select(x => x.Version))}]");
            });
    }

    private static bool IsDescending(IReadOnlyList<ReleaseNoteEntry> entries)
    {
        var versions = entries.Select(x => Version.Parse(x.Version)).ToList();

        return versions.Zip(versions.Skip(1)).All(x => x.First >= x.Second);
    }

    private static Arbitrary<(List<ReleaseNoteEntry> Releases, string SinceVersion)> ScenarioArb() =>
        Arb.From(
            Gen.Choose(0, 12)
                .SelectMany(count => VersionGen().ArrayOf(count))
                .SelectMany(versions =>
                    ThresholdGen(versions).Select(threshold =>
                        (versions.Select(x => CreateRelease(x)).ToList(), threshold))));

    private static Arbitrary<(List<ReleaseNoteEntry> Releases, string SinceVersion)> UnparsableScenarioArb() =>
        Arb.From(
            Gen.Choose(0, 12)
                .SelectMany(count => VersionGen().ArrayOf(count))
                .SelectMany(versions =>
                    Gen.Elements("", " ", "abc", "1", "x.y.z", "1.0.0-beta", "1..2", "-1.0.0")
                        .Select(threshold => (versions.Select(x => CreateRelease(x)).ToList(), threshold))));

    // Small numeric ranges make equal versions and equal prefixes likely, and some parts exceed 9.
    private static Gen<string> VersionGen() =>
        Gen.Choose(3, 4)
            .SelectMany(count => Gen.Frequency((3, Gen.Choose(0, 3)), (1, Gen.Choose(0, 120))).ArrayOf(count))
            .Select(x => string.Join('.', x));

    // Half of the thresholds equal an existing version (the boundary), the rest are random with two to four parts.
    private static Gen<string> ThresholdGen(string[] versions)
    {
        var random = Gen.Choose(2, 4)
            .SelectMany(count => Gen.Frequency((3, Gen.Choose(0, 3)), (1, Gen.Choose(0, 120))).ArrayOf(count))
            .Select(x => string.Join('.', x));

        if (versions.Length == 0)
            return random;

        return Gen.OneOf(Gen.Elements(versions), random);
    }

    private static ReleaseNoteEntry CreateRelease(string version) =>
        new(version, "2025-01-01", [new LocalizedNote("Nl", "En")]);
}
