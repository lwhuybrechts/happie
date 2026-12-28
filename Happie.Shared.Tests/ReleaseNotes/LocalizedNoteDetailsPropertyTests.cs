using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;
using Happie.Shared.Domain;
using Happie.Shared.ReleaseNotes;

namespace Happie.Shared.Tests.ReleaseNotes;

public class LocalizedNoteDetailsPropertyTests
{
    // Feature: whats-new, Property 2: Details selection by language with fallback.
    // Validates: Requirements 1.8, 1.10.
    [Property(MaxTest = 100)]
    public Property GetDetails_AnyNoteAndLocale_ReturnsRequestedDetailsOrFallsBackToOtherOrNull()
    {
        // Arrange.
        var arbitrary = Arb.From(
            NoteGenerator().SelectMany(note => Gen.Elements(Locale.Nl, Locale.En).Select(locale => (note, locale))));

        return Prop.ForAll(
            arbitrary,
            input =>
            {
                // Act.
                var result = input.note.GetDetails(input.locale);

                // Assert.
                var (requested, other) = input.locale == Locale.Nl
                    ? (input.note.NlDetails, input.note.EnDetails)
                    : (input.note.EnDetails, input.note.NlDetails);
                var expected = !string.IsNullOrWhiteSpace(requested)
                    ? requested
                    : !string.IsNullOrWhiteSpace(other) ? other : null;

                return (result == expected)
                    .Label($"Expected '{expected}' for {input.locale} but got '{result}'");
            });
    }

    private static Gen<LocalizedNote> NoteGenerator()
    {
        var details = Gen.OneOf(
            Gen.Constant<string?>(null),
            Gen.Constant<string?>(string.Empty),
            Gen.Constant<string?>("   "),
            Gen.Elements<string?>("Nu zie je meer.", "You can now see more.", "x y"));

        return Gen.Zip(details, details)
            .Select(x => new LocalizedNote("Nl", "En", x.Item1, x.Item2));
    }
}
