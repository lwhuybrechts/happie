using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;
using Happie.Shared.ReleaseNotes;

namespace Happie.Shared.Tests.ReleaseNotes;

public class ReleaseNotesSerializerFormatPropertyTests
{
    private const string NoteLinePrefix = "{ \"nl\": ";

    private static readonly string[] TextFragments =
    [
        "a", "Z", "7", " ", "\"", "\\", "/", "<", ">", "&", "'", "\n", "\r", "\t", "é", "€", "日本", "😀", "{ \"nl\": ", "nlDetails", "Nieuw"
    ];

    // Feature: whats-new, Property 4: Serialized notes are one line and omit absent details.
    // Validates: Requirements 2.6, 2.7
    [Property(MaxTest = 100)]
    public Property Serialize_AnyFile_WritesEachNoteOnOneLineAndOmitsAbsentDetails()
    {
        return Prop.ForAll(
            CreateFileGenerator().ToArbitrary(),
            file =>
            {
                // Arrange.
                var notes = file.Unreleased.Concat(file.Releases.SelectMany(x => x.Notes)).ToList();

                // Act.
                var json = ReleaseNotesSerializer.Serialize(file);

                // Assert.
                var noteLines = json
                    .Split('\n')
                    .Select(x => x.Trim())
                    .Where(x => x.StartsWith(NoteLinePrefix, StringComparison.Ordinal))
                    .ToList();

                var oneLinePerNote = noteLines.Count == notes.Count;
                var detailsMatch = oneLinePerNote
                    && notes.Zip(noteLines).All(x =>
                        x.First.HasDetails == x.Second.Contains(", \"nlDetails\": ", StringComparison.Ordinal)
                        && x.First.HasDetails == x.Second.Contains(", \"enDetails\": ", StringComparison.Ordinal));

                return (oneLinePerNote && detailsMatch && !json.Contains('\r'))
                    .Label($"Expected {notes.Count} note lines, found {noteLines.Count}. JSON: {json}");
            });
    }

    private static Gen<string> CreateTextGenerator() =>
        Gen.Choose(0, 5)
            .SelectMany(count => Gen.Elements(TextFragments).ArrayOf(count))
            .Select(x => string.Concat(x));

    private static Gen<string?> CreateOptionalTextGenerator() =>
        Gen.Frequency(
            (1, Gen.Constant<string?>(null)),
            (2, CreateTextGenerator().Select(x => (string?)x)));

    private static Gen<LocalizedNote> CreateNoteGenerator() =>
        CreateTextGenerator().SelectMany(nl =>
            CreateTextGenerator().SelectMany(en =>
                Gen.OneOf(
                    Gen.Constant(new LocalizedNote(nl, en)),
                    CreateTextGenerator().SelectMany(nlDetails =>
                        CreateTextGenerator().Select(enDetails => new LocalizedNote(nl, en, nlDetails, enDetails))),
                    CreateOptionalTextGenerator().SelectMany(nlDetails =>
                        CreateOptionalTextGenerator().Select(enDetails => new LocalizedNote(nl, en, nlDetails, enDetails))))));

    private static Gen<ReleaseNotesFile> CreateFileGenerator() =>
        Gen.Choose(0, 4)
            .SelectMany(count => CreateNoteGenerator().ArrayOf(count))
            .SelectMany(unreleased =>
                Gen.Choose(0, 4)
                    .SelectMany(count =>
                        Gen.Choose(0, 4)
                            .SelectMany(noteCount => CreateNoteGenerator().ArrayOf(noteCount))
                            .Select(notes => new ReleaseNoteEntry("1.0.1", "2026-01-01", notes))
                            .ArrayOf(count))
                    .Select(releases => new ReleaseNotesFile(unreleased, releases)));
}
