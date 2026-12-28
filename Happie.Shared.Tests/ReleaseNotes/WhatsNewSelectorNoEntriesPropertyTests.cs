using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;
using Happie.Shared.ReleaseNotes;

namespace Happie.Shared.Tests.ReleaseNotes;

public class WhatsNewSelectorNoEntriesPropertyTests
{
    // Feature: whats-new, Property 8: No entries unless the previous version is valid and lower.
    // Validates: Requirements 8.6, 8.7, 8.8.
    [Property(MaxTest = 100)]
    public Property GetNewEntries_ReportedVersionMissingOrInvalid_ReturnsEmpty()
    {
        // Arrange.
        var arbitrary = Arb.From(Gen.Zip(GenerateFile(), Gen.Zip(GenerateInvalidVersion(), GenerateVersion())));

        return Prop.ForAll(
            arbitrary,
            input =>
            {
                var (file, (reported, current)) = input;

                // Act.
                var result = WhatsNewSelector.GetNewEntries(file, reported, current);

                // Assert.
                return (result.Count == 0)
                    .Label($"Expected no entries for reported '{reported}' and current '{current}', got {result.Count}");
            });
    }

    // Feature: whats-new, Property 8: No entries unless the previous version is valid and lower.
    // Validates: Requirements 8.6, 8.7, 8.8.
    [Property(MaxTest = 100)]
    public Property GetNewEntries_ReportedVersionNotLowerThanCurrent_ReturnsEmpty()
    {
        // Arrange.
        var arbitrary = Arb.From(Gen.Zip(GenerateFile(), Gen.Zip(GenerateVersion(), GenerateVersion())));

        return Prop.ForAll(
            arbitrary,
            input =>
            {
                var (file, (first, second)) = input;
                var (current, reported) = System.Version.Parse(first) <= System.Version.Parse(second)
                    ? (first, second)
                    : (second, first);

                // Act.
                var result = WhatsNewSelector.GetNewEntries(file, reported, current);

                // Assert.
                return (result.Count == 0)
                    .Label($"Expected no entries for reported '{reported}' and current '{current}', got {result.Count}");
            });
    }

    // Feature: whats-new, Property 8: No entries unless the previous version is valid and lower.
    // Validates: Requirements 8.7.
    [Property(MaxTest = 100)]
    public Property GetNewEntries_CurrentVersionInvalid_ReturnsEmpty()
    {
        // Arrange.
        var reportedVersion = Gen.OneOf(Gen.Constant<string?>(null), GenerateVersion().Select(x => (string?)x));
        var arbitrary = Arb.From(Gen.Zip(GenerateFile(), Gen.Zip(reportedVersion, GenerateInvalidVersion())));

        return Prop.ForAll(
            arbitrary,
            input =>
            {
                var (file, (reported, current)) = input;

                // Act.
                var result = WhatsNewSelector.GetNewEntries(file, reported, current ?? string.Empty);

                // Assert.
                return (result.Count == 0)
                    .Label($"Expected no entries for reported '{reported}' and current '{current}', got {result.Count}");
            });
    }

    private static Gen<string> GenerateVersion() =>
        Gen.Choose(2, 4)
            .SelectMany(count => Gen.Choose(0, 120).ArrayOf(count))
            .Select(x => string.Join('.', x));

    // Null, empty, whitespace, text, a single number, too many parts, negative parts, and a prefixed version.
    private static Gen<string?> GenerateInvalidVersion() =>
        Gen.OneOf(
            Gen.Elements<string?>(null, "", " ", "abc", "1", "1.2.3.4.5", "1.-2.3", "v1.0.5", "1..2", "1.2.x"),
            Gen.Choose(0, 500).Select(x => (string?)x.ToString()),
            GenerateVersion().Select(x => (string?)("v" + x)));

    private static Gen<ReleaseNotesFile> GenerateFile()
    {
        var note = Gen.Elements("Nieuw", "Added", "é 😀").Select(x => new LocalizedNote(x, x));
        var date = Gen.Choose(0, 20000)
            .Select(x => new DateOnly(2000, 1, 1).AddDays(x).ToString("yyyy-MM-dd"));
        var entry = GenerateVersion().SelectMany(version =>
            date.SelectMany(dateValue =>
                Gen.Choose(0, 3)
                    .SelectMany(count => note.ArrayOf(count))
                    .Select(notes => new ReleaseNoteEntry(version, dateValue, notes))));

        return Gen.Choose(0, 6)
            .SelectMany(count => entry.ArrayOf(count))
            .Select(releases => new ReleaseNotesFile([], releases));
    }
}
