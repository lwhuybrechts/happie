using System.Globalization;
using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;
using Happie.Shared.ReleaseNotes;

namespace Happie.Shared.Tests.ReleaseNotes;

public class ReleaseNotesStampPropertyTests
{
    // Feature: release-notes, Property 6: Stamping moves the unreleased notes into a new first entry.
    // Validates: Requirements 6.2, 6.3, 6.8.
    [Property(MaxTest = 100)]
    public Property Stamp_ValidFileWithUnreleasedNotes_MovesNotesIntoNewFirstEntry()
    {
        // Arrange.
        var arbitrary = Arb.From(InputGenerator());

        return Prop.ForAll(
            arbitrary,
            input =>
            {
                var (file, version, date) = input;

                // Act.
                var result = ReleaseNotesStamper.Stamp(file, version, date);

                // Assert.
                var expectedDate = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                var first = result.File.Releases.FirstOrDefault();

                var unreleasedIsEmpty = result.File.Unreleased.Count == 0;
                var firstMatches = first is not null
                    && first.Version == version
                    && first.Date == expectedDate
                    && first.Notes.SequenceEqual(file.Unreleased);
                var olderUnchanged = result.File.Releases.Skip(1).SequenceEqual(file.Releases);
                var entryIsFirst = result.Entry is not null && result.Entry == first;

                return (unreleasedIsEmpty && firstMatches && olderUnchanged && entryIsFirst)
                    .Label($"unreleasedIsEmpty: {unreleasedIsEmpty}, firstMatches: {firstMatches}, olderUnchanged: {olderUnchanged}, entryIsFirst: {entryIsFirst}");
            });
    }

    private static Gen<(ReleaseNotesFile File, string Version, DateOnly Date)> InputGenerator()
    {
        var text = Gen.Elements("a", "Openbare gerechten", "Public dishes", "é \"quoted\"", "日本 😀");
        var note = Gen.Zip(text, text).Select(x => new LocalizedNote(x.Item1, x.Item2));
        var notes = (int minimum, int maximum) =>
            Gen.Choose(minimum, maximum).SelectMany(count => note.ArrayOf(count));
        var version = Gen.Choose(3, 4)
            .SelectMany(count => Gen.Choose(0, 120).ArrayOf(count))
            .Select(x => string.Join('.', x));
        var date = Gen.Choose(0, 20000)
            .Select(x => new DateOnly(2000, 1, 1).AddDays(x));
        var isoDate = date.Select(x => x.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

        var entry = version.SelectMany(versionValue =>
            isoDate.SelectMany(dateValue =>
                notes(1, 3).Select(notesValue =>
                    new ReleaseNoteEntry(versionValue, dateValue, notesValue))));

        var releases = Gen.Choose(0, 5)
            .SelectMany(count => entry.ArrayOf(count))
            .Select(x => x.DistinctBy(y => y.Version).ToList());

        return releases.SelectMany(releasesValue =>
            notes(1, 4).SelectMany(unreleased =>
                version
                    .Where(x => releasesValue.All(y => y.Version != x))
                    .SelectMany(newVersion => date.Select(newDate =>
                        (new ReleaseNotesFile(unreleased, releasesValue), newVersion, newDate)))));
    }
}
