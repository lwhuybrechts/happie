using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;
using Happie.Shared.ReleaseNotes;

namespace Happie.Shared.Tests.ReleaseNotes;

public class ReleaseNotesApplyPropertyTests
{
    // Feature: release-notes, Property 9: Apply adds the entry as newest, removes one occurrence of each of its notes from unreleased so later-added notes remain, and is idempotent.
    // Validates: Requirements 7.6.
    [Property(MaxTest = 100)]
    public Property Apply_AnyScenario_AddsEntryFirstKeepsLaterNotesAndIsIdempotent()
    {
        // Arrange.
        var arbitrary = Arb.From(ScenarioGenerator());

        return Prop.ForAll(
            arbitrary,
            scenario =>
            {
                // Act.
                var applied = ReleaseNotesStamper.Apply(scenario.File, scenario.Entry);
                var appliedAgain = ReleaseNotesStamper.Apply(applied, scenario.Entry);

                // Assert.
                var expectedReleases = new List<ReleaseNoteEntry> { scenario.Entry };
                expectedReleases.AddRange(scenario.File.Releases);

                var entryIsNewest = applied.Releases.SequenceEqual(expectedReleases);
                var laterNotesRemain = applied.Unreleased.SequenceEqual(scenario.LaterNotes);
                var isIdempotent = appliedAgain.Equals(applied)
                    || (appliedAgain.Unreleased.SequenceEqual(applied.Unreleased) && appliedAgain.Releases.SequenceEqual(applied.Releases));

                return (entryIsNewest && laterNotesRemain && isIdempotent)
                    .Label($"Entry newest: {entryIsNewest}, later notes remain: {laterNotesRemain}, idempotent: {isIdempotent}");
            });
    }

    private static Gen<ApplyScenario> ScenarioGenerator()
    {
        // A tiny note pool makes duplicates within and across the stamped and later notes likely.
        var note = Gen.Elements("one", "two", "three")
            .Select(x => new LocalizedNote($"nl {x}", $"en {x}"));
        var notes = Gen.Choose(0, 5).SelectMany(count => note.ArrayOf(count));

        var releases = Gen.Choose(0, 3)
            .SelectMany(count => ReleaseNotesGenerators.Entry().ArrayOf(count))
            .Select(x => x.Select(release => release with { Version = $"1.{release.Version.Replace('.', '0')}" }).ToList());

        return notes.SelectMany(stamped =>
            notes.SelectMany(later =>
                releases.Select(existing =>
                {
                    // The unreleased list at apply time is the stamped notes followed by the notes added after the build.
                    var entry = new ReleaseNoteEntry("999.0.0", "2025-01-31", stamped);
                    var file = new ReleaseNotesFile(stamped.Concat(later).ToList(), existing);

                    return new ApplyScenario(file, entry, later);
                })));
    }
}
