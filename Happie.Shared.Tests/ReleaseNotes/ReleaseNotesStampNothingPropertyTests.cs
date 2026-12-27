using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;
using Happie.Shared.ReleaseNotes;

namespace Happie.Shared.Tests.ReleaseNotes;

public class ReleaseNotesStampNothingPropertyTests
{
    // Feature: release-notes, Property 7: Stamping with nothing unreleased changes nothing.
    // Validates: Requirements 6.4
    [Property(MaxTest = 100)]
    public Property Stamp_ValidFileWithEmptyUnreleased_ReturnsEqualFileAndNoEntry()
    {
        return Prop.ForAll(
            ValidFileWithEmptyUnreleased().SelectMany(file => NewVersion(file).SelectMany(version => Date().Select(date => (file, version, date)))).ToArbitrary(),
            input =>
            {
                // Arrange.
                var (file, version, date) = input;

                // Act.
                var result = ReleaseNotesStamper.Stamp(file, version, date);

                // Assert.
                var isEqual = result.File.Unreleased.Count == 0
                    && result.File.Releases.Count == file.Releases.Count
                    && result.File.Releases.Zip(file.Releases).All(x =>
                        x.First.Version == x.Second.Version
                        && x.First.Date == x.Second.Date
                        && x.First.Notes.SequenceEqual(x.Second.Notes));

                return (isEqual && result.Entry is null)
                    .Label($"Expected an equal file and no entry, got entry: {result.Entry}");
            });
    }

    private static Gen<string> NewVersion(ReleaseNotesFile file) =>
        Gen.Choose(0, 120)
            .SelectMany(major => Gen.Choose(0, 120).SelectMany(minor => Gen.Choose(0, 120).Select(patch => $"{major}.{minor}.{patch}")))
            .Where(x => file.Releases.All(y => y.Version != x));

    private static Gen<DateOnly> Date() =>
        Gen.Choose(0, 20000).Select(x => new DateOnly(2000, 1, 1).AddDays(x));

    private static Gen<ReleaseNotesFile> ValidFileWithEmptyUnreleased()
    {
        var text = Gen.Elements("Openbare gerechten", "Public dishes", "Donkere modus", "Dark mode", "é€ \"quoted\"", "日本");
        var note = text.SelectMany(nl => text.Select(en => new LocalizedNote(nl, en)));
        var notes = Gen.Choose(1, 4)
            .SelectMany(count => note.ArrayOf(count))
            .Select(x => (IReadOnlyList<LocalizedNote>)x.ToList());

        var entry = Gen.Choose(0, 20000).SelectMany(days =>
            notes.Select(entryNotes => (days, entryNotes)));

        // The index in the version keeps every version distinct and valid.
        return Gen.Choose(0, 120)
            .SelectMany(major => Gen.Choose(0, 5).SelectMany(count => entry.ArrayOf(count).Select(entries => (major, entries))))
            .Select(x => new ReleaseNotesFile(
                new List<LocalizedNote>(),
                x.entries
                    .Select((item, index) => new ReleaseNoteEntry(
                        $"{x.major}.{index * 11}.{index}",
                        new DateOnly(2000, 1, 1).AddDays(item.days).ToString("yyyy-MM-dd"),
                        item.entryNotes))
                    .ToList()));
    }
}
