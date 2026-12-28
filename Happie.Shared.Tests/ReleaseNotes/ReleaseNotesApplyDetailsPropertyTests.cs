using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;
using Happie.Shared.ReleaseNotes;

namespace Happie.Shared.Tests.ReleaseNotes;

public class ReleaseNotesApplyDetailsPropertyTests
{
    // Feature: whats-new, Property 6: Applying a stamped entry compares notes with their details.
    // Validates: Requirements 2.9.
    [Property(MaxTest = 100)]
    public Property Apply_UnreleasedNoteWithOtherDetails_NoteRemainsUnreleased()
    {
        // Arrange.
        var arbitrary = Arb.From(InputGenerator());

        return Prop.ForAll(
            arbitrary,
            input =>
            {
                var (file, entry) = input;

                // Act.
                var result = ReleaseNotesStamper.Apply(file, entry);

                // Assert.
                var unreleasedKept = result.Unreleased.SequenceEqual(file.Unreleased);
                var entryAdded = result.Releases.FirstOrDefault() == entry;

                return (unreleasedKept && entryAdded)
                    .Label($"unreleasedKept: {unreleasedKept}, entryAdded: {entryAdded}");
            });
    }

    private static Gen<(ReleaseNotesFile File, ReleaseNoteEntry Entry)> InputGenerator()
    {
        var text = Gen.Elements("a", "Openbare gerechten", "Public dishes", "é \"quoted\"", "日本 😀");
        var details = Gen.Elements("Details", "Je kunt nu gerechten delen.", "You can now share dishes.", "é \"quoted\" 😀");

        // Details that are absent or set in both languages.
        var detailsPair = Gen.OneOf(
            Gen.Constant<(string?, string?)>((null, null)),
            Gen.Zip(details, details).Select(x => ((string?)x.Item1, (string?)x.Item2)));

        // Two different details pairs.
        var differentPairs = Gen.Zip(detailsPair, detailsPair)
            .Where(x => x.Item1 != x.Item2);

        var otherNote = Gen.Zip(text, text).Select(x => new LocalizedNote(x.Item1 + "-other", x.Item2 + "-other"));
        var otherNotes = Gen.Choose(0, 3).SelectMany(count => otherNote.ArrayOf(count));

        return Gen.Zip(text, text).SelectMany(texts =>
            differentPairs.SelectMany(pairs =>
                otherNotes.Select(others =>
                {
                    var stamped = new LocalizedNote(texts.Item1, texts.Item2, pairs.Item1.Item1, pairs.Item1.Item2);
                    var unreleased = new LocalizedNote(texts.Item1, texts.Item2, pairs.Item2.Item1, pairs.Item2.Item2);

                    var entry = new ReleaseNoteEntry("999.0.0", "2025-01-31", new List<LocalizedNote> { stamped });
                    var file = new ReleaseNotesFile(others.Append(unreleased).ToList(), new List<ReleaseNoteEntry>());

                    return (file, entry);
                })));
    }
}
