using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;
using Happie.Shared.ReleaseNotes;

namespace Happie.Shared.Tests.ReleaseNotes;

public class ReleaseNotesStampExistingVersionPropertyTests
{
    // Feature: release-notes, Property 8: Stamping an existing version fails.
    // Validates: Requirements 6.7.
    [Property(MaxTest = 100)]
    public Property Stamp_ValidFileWithExistingVersion_ThrowsInvalidOperationException()
    {
        // Arrange.
        var arbitrary = Arb.From(ScenarioGenerator());

        return Prop.ForAll(
            arbitrary,
            scenario =>
            {
                var (file, version, date) = scenario;
                Exception? thrown = null;

                // Act.
                try
                {
                    ReleaseNotesStamper.Stamp(file, version, date);
                }
                catch (Exception exception)
                {
                    thrown = exception;
                }

                // Assert.
                return (thrown is InvalidOperationException)
                    .Label($"Expected InvalidOperationException for existing version '{version}', got: {thrown?.GetType().Name ?? "no exception"}");
            });
    }

    private static Gen<(ReleaseNotesFile File, string Version, DateOnly Date)> ScenarioGenerator()
    {
        var text = Gen.Elements("Nieuw", "Added", "Openbare gerechten", "Public dishes", "é", "日本");
        var note = Gen.Zip(text, text).Select(x => new LocalizedNote(x.Item1, x.Item2));
        var notes = Gen.Choose(0, 4).SelectMany(count => note.ArrayOf(count));
        var nonEmptyNotes = Gen.Choose(1, 4).SelectMany(count => note.ArrayOf(count));
        var date = Gen.Choose(0, 20000).Select(x => new DateOnly(2000, 1, 1).AddDays(x));

        // Distinct numeric versions, some with parts above 9.
        var minors = Gen.Choose(1, 5)
            .SelectMany(count => Gen.Choose(0, 120).ArrayOf(count))
            .Select(x => x.Distinct().ToList());

        return minors.SelectMany(values =>
            Gen.Choose(0, values.Count - 1).SelectMany(index =>
                notes.SelectMany(unreleased =>
                    date.SelectMany(stampDate =>
                        nonEmptyNotes.SelectMany(entryNotes =>
                            Gen.Choose(0, 1).Select(_ =>
                            {
                                var releases = values
                                    .Select(x => new ReleaseNoteEntry($"1.0.{x}", "2025-01-31", entryNotes))
                                    .ToList();

                                return (
                                    new ReleaseNotesFile(unreleased, releases),
                                    $"1.0.{values[index]}",
                                    stampDate);
                            }))))));
    }
}
