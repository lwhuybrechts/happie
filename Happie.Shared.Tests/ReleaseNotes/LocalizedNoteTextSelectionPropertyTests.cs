using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;
using Happie.Shared.Domain;
using Happie.Shared.ReleaseNotes;

namespace Happie.Shared.Tests.ReleaseNotes;

public class LocalizedNoteTextSelectionPropertyTests
{
    // Feature: release-notes, Property 3: Text selection by language with fallback.
    // Validates: Requirements 2.3, 3.5.
    [Property(MaxTest = 100)]
    public Property GetText_AnyNoteAndLocale_ReturnsRequestedTextOrFallsBackToOther()
    {
        // Arrange.
        var arbitrary = Arb.From(
            NoteGenerator().SelectMany(note => Gen.Elements(Locale.Nl, Locale.En).Select(locale => (note, locale))));

        return Prop.ForAll(
            arbitrary,
            input =>
            {
                // Act.
                var result = input.note.GetText(input.locale);

                // Assert.
                var (requested, other) = input.locale == Locale.Nl
                    ? (input.note.Nl, input.note.En)
                    : (input.note.En, input.note.Nl);
                var expected = requested.Length > 0 ? requested : other;

                return (result == expected)
                    .Label($"Expected '{expected}' for {input.locale} but got '{result}'");
            });
    }

    private static Gen<LocalizedNote> NoteGenerator()
    {
        var text = Gen.OneOf(
            Gen.Constant(string.Empty),
            Gen.Elements("a", "b", "Openbare gerechten", "Public dishes", "x y"));

        return Gen.Zip(text, text).Select(x => new LocalizedNote(x.Item1, x.Item2));
    }
}
