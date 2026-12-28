using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;
using Happie.Shared.ReleaseNotes;

namespace Happie.Shared.Tests.ReleaseNotes;

public class ReleaseNotesDetailsValidationPropertyTests
{
    // Feature: whats-new, Property 3: Details must be complete and within the limit (invalid details report problems).
    // Validates: Requirements 2.3, 2.4.
    [Property(MaxTest = 100)]
    public Property Validate_FileWithInvalidDetails_ReportsAtLeastOneProblem()
    {
        // Arrange.
        var arbitrary = Arb.From(FileWithInvalidDetailsGenerator());

        return Prop.ForAll(
            arbitrary,
            file =>
            {
                // Act.
                var problems = file.Validate();

                // Assert.
                return (problems.Count > 0)
                    .Label("Expected at least one problem for invalid details.");
            });
    }

    // Feature: whats-new, Property 3: Details must be complete and within the limit (absent or valid details report no problems).
    // Validates: Requirements 2.2, 2.4.
    [Property(MaxTest = 100)]
    public Property Validate_FileWithAbsentOrValidDetails_ReportsNoProblems()
    {
        // Arrange.
        var arbitrary = Arb.From(FileWithValidDetailsGenerator());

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

    // Lengths around the limit, including exactly 1000 and 1001, plus arbitrary lengths up to 1100.
    private static Gen<int> LengthGenerator() =>
        Gen.Choose(0, 2).SelectMany(kind => kind switch
        {
            0 => Gen.Elements(999, 1000, 1001, 1002),
            1 => Gen.Elements(1, 2, 10, 500),
            _ => Gen.Choose(1, 1100),
        });

    private static Gen<string> TextOfLengthGenerator(int length) =>
        Gen.Elements('a', 'é', '日', '.').Select(x => new string(x, length));

    // Non-empty details of at most 1000 characters.
    private static Gen<string> ValidDetailsGenerator() =>
        LengthGenerator()
            .Where(x => x is >= 1 and <= ReleaseNotesFile.MaxDetailsLength)
            .SelectMany(TextOfLengthGenerator);

    // Details longer than 1000 characters.
    private static Gen<string> TooLongDetailsGenerator() =>
        LengthGenerator()
            .Where(x => x > ReleaseNotesFile.MaxDetailsLength)
            .SelectMany(TextOfLengthGenerator);

    private static Gen<string> BlankDetailsGenerator() =>
        Gen.Elements(string.Empty, " ", "   ", "\t", "\n", " \t\n ");

    private static Gen<string> AnyDetailsGenerator() =>
        Gen.Choose(0, 2).SelectMany(kind => kind switch
        {
            0 => ValidDetailsGenerator(),
            1 => TooLongDetailsGenerator(),
            _ => BlankDetailsGenerator(),
        });

    // A note without details, or with two valid details texts.
    private static Gen<LocalizedNote> ValidNoteGenerator() =>
        Gen.Choose(0, 1).SelectMany(kind => kind == 0
            ? Gen.Constant(new LocalizedNote("Nieuw", "Added"))
            : ValidDetailsGenerator().SelectMany(nl =>
                ValidDetailsGenerator().Select(en => new LocalizedNote("Nieuw", "Added", nl, en))));

    // A note with exactly one defect in its details: one-sided, blank, or too long.
    private static Gen<LocalizedNote> InvalidNoteGenerator() =>
        Gen.Choose(0, 3).SelectMany(kind => kind switch
        {
            // Only Dutch details.
            0 => AnyDetailsGenerator().Select(nl => new LocalizedNote("Nieuw", "Added", nl, null)),
            // Only English details.
            1 => AnyDetailsGenerator().Select(en => new LocalizedNote("Nieuw", "Added", null, en)),
            // A blank text in one or both languages, with a valid or blank counterpart.
            2 => BlankDetailsGenerator().SelectMany(blank =>
                Gen.Choose(0, 2).SelectMany(side =>
                    ValidDetailsGenerator().Select(valid => side switch
                    {
                        0 => new LocalizedNote("Nieuw", "Added", blank, valid),
                        1 => new LocalizedNote("Nieuw", "Added", valid, blank),
                        _ => new LocalizedNote("Nieuw", "Added", blank, blank),
                    }))),
            // A too long text in one or both languages, with a valid counterpart.
            _ => TooLongDetailsGenerator().SelectMany(tooLong =>
                Gen.Choose(0, 2).SelectMany(side =>
                    ValidDetailsGenerator().Select(valid => side switch
                    {
                        0 => new LocalizedNote("Nieuw", "Added", tooLong, valid),
                        1 => new LocalizedNote("Nieuw", "Added", valid, tooLong),
                        _ => new LocalizedNote("Nieuw", "Added", tooLong, tooLong),
                    }))),
        });

    // Places the note in the unreleased list or in a release.
    private static Gen<ReleaseNotesFile> FileWithNoteGenerator(Gen<LocalizedNote> noteGenerator) =>
        noteGenerator.SelectMany(note =>
            Gen.Elements(true, false).Select(inRelease => inRelease
                ? new ReleaseNotesFile(
                    new List<LocalizedNote>(),
                    new List<ReleaseNoteEntry> { new("1.0.1", "2025-01-31", new List<LocalizedNote> { note }) })
                : new ReleaseNotesFile(
                    new List<LocalizedNote> { note },
                    new List<ReleaseNoteEntry>())));

    private static Gen<ReleaseNotesFile> FileWithInvalidDetailsGenerator() =>
        FileWithNoteGenerator(InvalidNoteGenerator());

    private static Gen<ReleaseNotesFile> FileWithValidDetailsGenerator() =>
        FileWithNoteGenerator(ValidNoteGenerator());
}
