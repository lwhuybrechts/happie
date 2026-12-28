using FsCheck;
using FsCheck.Fluent;
using Happie.Shared.ReleaseNotes;

namespace Happie.Shared.Tests.ReleaseNotes;

/// <summary>Shared FsCheck generators for the release notes property tests.</summary>
public static class ReleaseNotesGenerators
{
    private static readonly string[] TextFragments =
    [
        "a", "Z", "7", " ", "  ", "\"", "\\", "/", "<", ">", "&", "'", "\n", "\t", "é", "ü", "€", "日本", "😀", "Nieuw", "Added"
    ];

    /// <summary>Generates text that may be empty, whitespace, or contain characters that JSON escapes.</summary>
    public static Gen<string> Text() =>
        Gen.Choose(0, 5)
            .SelectMany(count => Gen.Elements(TextFragments).ArrayOf(count))
            .Select(x => string.Concat(x));

    /// <summary>Generates a version with three or four numeric parts, some above 9.</summary>
    public static Gen<string> Version() =>
        Gen.Choose(3, 4)
            .SelectMany(count => Gen.Choose(0, 120).ArrayOf(count))
            .Select(x => string.Join('.', x));

    /// <summary>Generates an ISO 8601 date.</summary>
    public static Gen<string> Date() =>
        Gen.Choose(0, 20000)
            .Select(x => new DateOnly(2000, 1, 1).AddDays(x).ToString("yyyy-MM-dd"));

    /// <summary>Generates a localized note.</summary>
    public static Gen<LocalizedNote> Note() =>
        Text().SelectMany(nl => Text().Select(en => new LocalizedNote(nl, en)));

    /// <summary>Generates valid details text: not blank and at most 1000 characters, with some near the limit.</summary>
    public static Gen<string> DetailsText() =>
        Gen.Frequency(
            (4, Text().Select(x => "D" + x)),
            (1, Gen.Choose(990, 1000).Select(x => new string('d', x))));

    /// <summary>Generates a note with valid details in both languages.</summary>
    public static Gen<LocalizedNote> NoteWithDetails() =>
        Text().SelectMany(nl =>
            Text().SelectMany(en =>
                DetailsText().SelectMany(nlDetails =>
                    DetailsText().Select(enDetails => new LocalizedNote(nl, en, nlDetails, enDetails)))));

    /// <summary>Generates a note that has details or has none.</summary>
    public static Gen<LocalizedNote> NoteWithOrWithoutDetails() =>
        Gen.OneOf(Note(), NoteWithDetails());

    /// <summary>Generates a release notes file whose notes have details or have none.</summary>
    public static Gen<ReleaseNotesFile> FileWithDetails() =>
        Gen.Choose(0, 4)
            .SelectMany(count => NoteWithOrWithoutDetails().ArrayOf(count))
            .SelectMany(unreleased =>
                Gen.Choose(0, 5)
                    .SelectMany(count => EntryWithDetails().ArrayOf(count))
                    .Select(releases => new ReleaseNotesFile(unreleased, releases)));

    private static Gen<ReleaseNoteEntry> EntryWithDetails() =>
        Version().SelectMany(version =>
            Date().SelectMany(date =>
                Gen.Choose(0, 4)
                    .SelectMany(count => NoteWithOrWithoutDetails().ArrayOf(count))
                    .Select(notes => new ReleaseNoteEntry(version, date, notes))));

    /// <summary>Generates a release entry with zero to four notes.</summary>
    public static Gen<ReleaseNoteEntry> Entry() =>
        Version().SelectMany(version =>
            Date().SelectMany(date =>
                Gen.Choose(0, 4)
                    .SelectMany(count => Note().ArrayOf(count))
                    .Select(notes => new ReleaseNoteEntry(version, date, notes))));

    /// <summary>Generates a release notes file, with duplicate versions possible.</summary>
    public static Gen<ReleaseNotesFile> File() =>
        Gen.Choose(0, 4)
            .SelectMany(count => Note().ArrayOf(count))
            .SelectMany(unreleased =>
                Gen.Choose(0, 5)
                    .SelectMany(count => Entry().ArrayOf(count))
                    .Select(releases => new ReleaseNotesFile(unreleased, releases)));
}
