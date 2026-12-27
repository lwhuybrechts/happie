using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;
using Happie.Shared.ReleaseNotes;

namespace Happie.Shared.Tests.ReleaseNotes;

public class ReleaseNotesCompletenessPropertyTests
{
    // Feature: release-notes, Property 5: Entries and notes must be complete (incomplete files report problems).
    // Validates: Requirements 4.5, 5.11, 5.12.
    [Property(MaxTest = 100)]
    public Property Validate_FileWithIncompleteEntryOrNote_ReportsAtLeastOneProblem()
    {
        // Arrange.
        var arbitrary = Arb.From(IncompleteFileGenerator());

        return Prop.ForAll(
            arbitrary,
            file =>
            {
                // Act.
                var problems = file.Validate();

                // Assert.
                return (problems.Count > 0)
                    .Label("Expected at least one problem for an incomplete file.");
            });
    }

    // Feature: release-notes, Property 5: Entries and notes must be complete (complete files report no problems).
    // Validates: Requirements 4.5, 5.11, 5.12.
    [Property(MaxTest = 100)]
    public Property Validate_FileWithCompleteEntriesAndNotes_ReportsNoProblems()
    {
        // Arrange.
        var arbitrary = Arb.From(CompleteFileGenerator());

        return Prop.ForAll(
            arbitrary,
            file =>
            {
                // Act.
                var problems = file.Validate();

                // Assert.
                return (problems.Count == 0)
                    .Label($"Expected no problems, got: [{string.Join("; ", problems)}]");
            });
    }

    private static Gen<string> FilledTextGenerator() =>
        Gen.Elements("a", "Nieuw", "Added", "é", "日本", "Openbare gerechten");

    private static Gen<string> BlankTextGenerator() =>
        Gen.Elements(string.Empty, " ", "  ", "\t", "\n");

    private static Gen<LocalizedNote> CompleteNoteGenerator() =>
        FilledTextGenerator().SelectMany(nl => FilledTextGenerator().Select(en => new LocalizedNote(nl, en)));

    // A note where Dutch, English or both are blank.
    private static Gen<LocalizedNote> IncompleteNoteGenerator() =>
        Gen.Choose(0, 2).SelectMany(kind =>
            BlankTextGenerator().SelectMany(blank =>
                FilledTextGenerator().Select(filled => kind switch
                {
                    0 => new LocalizedNote(blank, filled),
                    1 => new LocalizedNote(filled, blank),
                    _ => new LocalizedNote(blank, blank),
                })));

    private static Gen<IReadOnlyList<LocalizedNote>> CompleteNotesGenerator(int minimum) =>
        Gen.Choose(minimum, 4)
            .SelectMany(count => CompleteNoteGenerator().ArrayOf(count))
            .Select(x => (IReadOnlyList<LocalizedNote>)x.ToList());

    // Complete entries with distinct valid versions and ISO dates.
    private static Gen<List<ReleaseNoteEntry>> CompleteEntriesGenerator() =>
        Gen.Choose(0, 5).SelectMany(count =>
            ReleaseNotesGenerators.Version().ArrayOf(count).SelectMany(versions =>
                versions.Distinct().Select(version =>
                    ReleaseNotesGenerators.Date().SelectMany(date =>
                        CompleteNotesGenerator(1).Select(notes => new ReleaseNoteEntry(version, date, notes))))
                    .ToList()
                    .Aggregate(
                        Gen.Constant(new List<ReleaseNoteEntry>()),
                        (listGen, entryGen) => listGen.SelectMany(list => entryGen.Select(entry => new List<ReleaseNoteEntry>(list) { entry })))));

    private static Gen<ReleaseNotesFile> CompleteFileGenerator() =>
        CompleteNotesGenerator(0).SelectMany(unreleased =>
            CompleteEntriesGenerator().Select(releases => new ReleaseNotesFile(unreleased, releases)));

    // Starts from a complete file and adds exactly one defect: an entry without notes, an incomplete unreleased note, or an incomplete note in a release.
    private static Gen<ReleaseNotesFile> IncompleteFileGenerator() =>
        CompleteFileGenerator().SelectMany(file =>
            IncompleteNoteGenerator().SelectMany(badNote =>
                Gen.Choose(0, 2).Select(kind =>
                {
                    switch (kind)
                    {
                        case 0:
                            var emptyEntry = new ReleaseNoteEntry("99.99.99", "2025-01-31", new List<LocalizedNote>());
                            return file with { Releases = file.Releases.Append(emptyEntry).ToList() };
                        case 1:
                            return file with { Unreleased = file.Unreleased.Append(badNote).ToList() };
                        default:
                            var badEntry = new ReleaseNoteEntry("99.99.99", "2025-01-31", new List<LocalizedNote> { badNote });
                            return file with { Releases = file.Releases.Append(badEntry).ToList() };
                    }
                })));
}
