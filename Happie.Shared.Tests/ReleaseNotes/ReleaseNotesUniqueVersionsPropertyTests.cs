using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;
using Happie.Shared.ReleaseNotes;

namespace Happie.Shared.Tests.ReleaseNotes;

public class ReleaseNotesUniqueVersionsPropertyTests
{
    // Feature: release-notes, Property 4: Versions are unique per file.
    // Validates: Requirements 4.3.
    [Property(MaxTest = 100)]
    public Property Validate_AnyFile_ReportsDuplicateVersionIfAndOnlyIfTwoEntriesShareVersion()
    {
        // Arrange.
        var arbitrary = Arb.From(FileGenerator());

        return Prop.ForAll(
            arbitrary,
            file =>
            {
                // Act.
                var problems = file.Validate();

                // Assert.
                var hasDuplicate = file.Releases.Select(x => x.Version).Distinct().Count() < file.Releases.Count;
                var reportsDuplicate = problems.Any(x => x.Contains("appears more than once"));

                return (reportsDuplicate == hasDuplicate)
                    .Label($"Expected duplicate problem: {hasDuplicate}, reported: {reportsDuplicate}, problems: [{string.Join("; ", problems)}]");
            });
    }

    private static Gen<ReleaseNotesFile> FileGenerator()
    {
        // A small version pool makes duplicates likely, and includes invalid formats.
        var version = Gen.Elements("1.0.1", "1.0.2", "1.0.10", "1.2.3.4", "2.0.0", "abc", string.Empty);
        var date = Gen.Elements("2025-01-31", "2025-13-45", "yesterday");
        var text = Gen.Elements(string.Empty, " ", "a", "Openbare gerechten");
        var note = Gen.Zip(text, text).Select(x => new LocalizedNote(x.Item1, x.Item2));
        var notes = note.ListOf().Select(x => (IReadOnlyList<LocalizedNote>)x.ToList());

        var entry = version.SelectMany(versionValue =>
            date.SelectMany(dateValue =>
                notes.Select(notesValue => new ReleaseNoteEntry(versionValue, dateValue, notesValue))));

        return Gen.Zip(notes, entry.ListOf())
            .Select(x => new ReleaseNotesFile(x.Item1, x.Item2.ToList()));
    }
}
