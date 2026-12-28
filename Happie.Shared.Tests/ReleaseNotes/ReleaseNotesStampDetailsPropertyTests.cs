using System.Globalization;
using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;
using Happie.Shared.ReleaseNotes;

namespace Happie.Shared.Tests.ReleaseNotes;

public class ReleaseNotesStampDetailsPropertyTests
{
    // Feature: whats-new, Property 5: Stamping keeps the details.
    // Validates: Requirements 2.8.
    [Property(MaxTest = 100)]
    public Property Stamp_UnreleasedNotesWithDetails_FirstReleaseKeepsNotesAndDetailsInOrder()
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
                var first = result.File.Releases.FirstOrDefault();

                var notesMatch = first is not null
                    && first.Version == version
                    && first.Notes.SequenceEqual(file.Unreleased);
                var detailsMatch = first is not null
                    && first.Notes.Select(x => (x.NlDetails, x.EnDetails))
                        .SequenceEqual(file.Unreleased.Select(x => (x.NlDetails, x.EnDetails)));
                var olderUnchanged = result.File.Releases.Skip(1).SequenceEqual(file.Releases);

                return (notesMatch && detailsMatch && olderUnchanged)
                    .Label($"notesMatch: {notesMatch}, detailsMatch: {detailsMatch}, olderUnchanged: {olderUnchanged}");
            });
    }

    private static Gen<(ReleaseNotesFile File, string Version, DateOnly Date)> InputGenerator()
    {
        var text = Gen.Elements("a", "Openbare gerechten", "Public dishes", "é \"quoted\"", "日本 😀");
        var details = Gen.Elements("Details", "Je kunt nu gerechten delen.", "You can now share dishes.\nSecond line.", "é \"quoted\" 😀");
        var withoutDetails = Gen.Zip(text, text).Select(x => new LocalizedNote(x.Item1, x.Item2));
        var withDetails = Gen.Zip(Gen.Zip(text, text), Gen.Zip(details, details))
            .Select(x => new LocalizedNote(x.Item1.Item1, x.Item1.Item2, x.Item2.Item1, x.Item2.Item2));
        var note = Gen.OneOf(withoutDetails, withDetails);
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

        // At least one unreleased note has details.
        var unreleasedNotes = withDetails.SelectMany(first =>
            notes(0, 3).Select(rest => rest.Prepend(first).ToArray()));

        return releases.SelectMany(releasesValue =>
            unreleasedNotes.SelectMany(unreleased =>
                version
                    .Where(x => releasesValue.All(y => y.Version != x))
                    .SelectMany(newVersion => date.Select(newDate =>
                        (new ReleaseNotesFile(unreleased, releasesValue), newVersion, newDate)))));
    }
}
