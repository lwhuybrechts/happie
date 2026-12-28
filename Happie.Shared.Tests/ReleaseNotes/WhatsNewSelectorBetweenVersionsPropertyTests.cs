using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;
using Happie.Shared.ReleaseNotes;

namespace Happie.Shared.Tests.ReleaseNotes;

/// <summary>Property-based tests for <see cref="WhatsNewSelector.GetNewEntries"/> between two versions.</summary>
public class WhatsNewSelectorBetweenVersionsPropertyTests
{
    // Feature: whats-new, Property 9: The new entries are exactly those between the two versions
    /// <summary>
    /// For any file and any reported and current version where the current version is higher, GetNewEntries returns
    /// exactly the releases with reported &lt; version &lt;= current, in descending numeric order, and the list is empty
    /// if and only if no such release exists.
    /// **Validates: Requirements 8.9, 8.10, 9.3**
    /// </summary>
    [Property(MaxTest = 100)]
    public Property GetNewEntries_AnyFileAndVersions_ReturnsExactlyReleasesBetweenVersionsNewestFirst()
    {
        return Prop.ForAll(
            SeedArb(),
            seed =>
            {
                // Arrange.
                var (releases, reportedVersion, currentVersion) = CreateScenario(seed);
                var file = new ReleaseNotesFile([], releases);
                var reported = Version.Parse(reportedVersion);
                var current = Version.Parse(currentVersion);

                // Act.
                var result = WhatsNewSelector.GetNewEntries(file, reportedVersion, currentVersion);

                // Assert.
                var expected = releases
                    .Where(x => Version.Parse(x.Version) > reported && Version.Parse(x.Version) <= current)
                    .ToList();
                var hasSameEntries = result.Count == expected.Count
                    && expected.All(x => result.Count(y => ReferenceEquals(x, y)) == 1);
                var versions = result.Select(x => Version.Parse(x.Version)).ToList();
                var isDescending = versions.Zip(versions.Skip(1)).All(x => x.First >= x.Second);
                var isEmptyOnlyWithoutMatch = (result.Count == 0) == (expected.Count == 0);

                return (hasSameEntries && isDescending && isEmptyOnlyWithoutMatch)
                    .Label($"releases=[{string.Join(", ", releases.Select(x => x.Version))}], reported={reportedVersion}, current={currentVersion}, output=[{string.Join(", ", result.Select(x => x.Version))}]");
            });
    }

    // Feature: whats-new, Property 9: The new entries are exactly those between the two versions
    /// <summary>
    /// The release equal to the reported version is excluded, the release equal to the current version is included,
    /// and 1.0.10 counts as higher than 1.0.9.
    /// **Validates: Requirements 8.9, 8.10, 9.3**
    /// </summary>
    [Fact]
    public void GetNewEntries_ReleasesEqualToBothVersions_ExcludesReportedAndIncludesCurrent()
    {
        // Arrange.
        var file = new ReleaseNotesFile([], [CreateRelease("1.0.9"), CreateRelease("1.0.10"), CreateRelease("1.0.11")]);

        // Act.
        var result = WhatsNewSelector.GetNewEntries(file, "1.0.9", "1.0.10");

        // Assert.
        Assert.Equal(["1.0.10"], result.Select(x => x.Version));
    }

    private static Arbitrary<int> SeedArb() => Arb.From(Gen.Choose(0, int.MaxValue - 1));

    private static (List<ReleaseNoteEntry> Releases, string Reported, string Current) CreateScenario(int seed)
    {
        // Between 0 and 15 entries. Version parts go up to 120, and the small ranges make equal prefixes likely.
        var random = new Random(seed);
        var count = random.Next(0, 16);
        var releases = new List<ReleaseNoteEntry>();
        for (var index = 0; index < count; index++)
            releases.Add(CreateRelease(CreateVersion(random)));

        // Half of the time, a version is taken from the file so it equals a release version.
        var first = PickVersion(random, releases);
        var second = PickVersion(random, releases);
        var lower = Version.Parse(first) <= Version.Parse(second) ? first : second;
        var higher = lower == first ? second : first;

        // Equal versions are made distinct, because the current version must be higher.
        if (Version.Parse(lower) == Version.Parse(higher))
        {
            var parsed = Version.Parse(higher);
            higher = $"{parsed.Major}.{parsed.Minor}.{parsed.Build + 1}";
        }

        return (releases, lower, higher);
    }

    private static string PickVersion(Random random, List<ReleaseNoteEntry> releases)
    {
        if (releases.Count > 0 && random.Next(2) == 0)
            return releases[random.Next(releases.Count)].Version;

        return CreateVersion(random);
    }

    private static string CreateVersion(Random random)
    {
        var parts = new List<int>
        {
            random.Next(0, 3),
            random.Next(0, 3) == 0 ? random.Next(0, 121) : random.Next(0, 13),
            random.Next(0, 3) == 0 ? random.Next(0, 121) : random.Next(0, 13),
        };

        if (random.Next(4) == 0)
            parts.Add(random.Next(0, 121));

        return string.Join('.', parts);
    }

    private static ReleaseNoteEntry CreateRelease(string version) =>
        new(version, "2025-01-01", [new LocalizedNote("Nl", "En")]);
}
