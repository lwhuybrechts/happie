using System.Text.Json;
using Happie.ReleaseNotesTool;
using Happie.Shared.ReleaseNotes;

namespace Happie.Shared.Tests.ReleaseNotes;

public class ReleaseNotesCommandsTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "happie-release-notes-" + Guid.NewGuid().ToString("N"));

    private readonly StringWriter _error = new();

    public ReleaseNotesCommandsTests()
    {
        Directory.CreateDirectory(_directory);
    }

    public void Dispose()
    {
        Directory.Delete(_directory, true);
    }

    [Fact]
    public void Run_StampWithUnreleasedNotes_WritesStampedFileAndEntry()
    {
        // Arrange.
        var filePath = WriteFile(CreateFile(unreleased: [CreateNote("Nieuw", "New")]));
        var entryPath = Path.Combine(_directory, "entry.json");
        var expectedEntry = new ReleaseNoteEntry("1.0.5", "2026-01-05", [CreateNote("Nieuw", "New")]);
        var expectedFile = ReleaseNotesSerializer.Serialize(CreateFile(releases: [expectedEntry]));

        // Act.
        var exitCode = Run("stamp", "--file", filePath, "--version", "1.0.5", "--date", "2026-01-05", "--entry-out", entryPath);

        // Assert.
        var entry = ReadEntry(entryPath);
        Assert.Equal(
            (0, expectedFile, expectedEntry.Version, expectedEntry.Date, "Nieuw|New"),
            (exitCode, File.ReadAllText(filePath), entry.Version, entry.Date, string.Join(",", entry.Notes.Select(x => x.Nl + "|" + x.En))));
    }

    [Fact]
    public void Run_StampWithoutUnreleasedNotes_WritesNoEntryFile()
    {
        // Arrange.
        var original = CreateFile(releases: [new ReleaseNoteEntry("1.0.1", "2026-01-01", [CreateNote("Oud", "Old")])]);
        var filePath = WriteFile(original);
        var entryPath = Path.Combine(_directory, "entry.json");

        // Act.
        var exitCode = Run("stamp", "--file", filePath, "--version", "1.0.5", "--date", "2026-01-05", "--entry-out", entryPath);

        // Assert.
        Assert.Equal(
            (0, ReleaseNotesSerializer.Serialize(original), false),
            (exitCode, File.ReadAllText(filePath), File.Exists(entryPath)));
    }

    [Fact]
    public void Run_StampInvalidFile_ReturnsFailure()
    {
        // Arrange.
        var filePath = WriteFile(CreateFile(unreleased: [CreateNote("", "New")]));
        var entryPath = Path.Combine(_directory, "entry.json");

        // Act.
        var exitCode = Run("stamp", "--file", filePath, "--version", "1.0.5", "--date", "2026-01-05", "--entry-out", entryPath);

        // Assert.
        Assert.Equal(1, exitCode);
    }

    [Fact]
    public void Run_StampExistingVersion_ReturnsFailure()
    {
        // Arrange.
        var filePath = WriteFile(CreateFile(
            unreleased: [CreateNote("Nieuw", "New")],
            releases: [new ReleaseNoteEntry("1.0.5", "2026-01-01", [CreateNote("Oud", "Old")])]));
        var entryPath = Path.Combine(_directory, "entry.json");

        // Act.
        var exitCode = Run("stamp", "--file", filePath, "--version", "1.0.5", "--date", "2026-01-05", "--entry-out", entryPath);

        // Assert.
        Assert.Equal(1, exitCode);
    }

    [Fact]
    public void Run_ApplyTwice_LeavesFileUnchangedAfterFirstApply()
    {
        // Arrange.
        var filePath = WriteFile(CreateFile(unreleased: [CreateNote("Nieuw", "New"), CreateNote("Later", "Later")]));
        var entryPath = Path.Combine(_directory, "entry.json");
        File.WriteAllText(entryPath, """{ "version": "1.0.5", "date": "2026-01-05", "notes": [ { "nl": "Nieuw", "en": "New" } ] }""");
        Run("apply", "--file", filePath, "--entry", entryPath);
        var afterFirstApply = File.ReadAllText(filePath);

        // Act.
        var exitCode = Run("apply", "--file", filePath, "--entry", entryPath);

        // Assert.
        Assert.Equal((0, afterFirstApply), (exitCode, File.ReadAllText(filePath)));
    }

    [Fact]
    public void Run_StampWithDetails_KeepsDetailsInFileAndEntry()
    {
        // Arrange.
        var note = CreateNoteWithDetails("Nieuw", "New");
        var filePath = WriteFile(CreateFile(unreleased: [note]));
        var entryPath = Path.Combine(_directory, "entry.json");
        var expectedEntry = new ReleaseNoteEntry("1.0.5", "2026-01-05", [note]);
        var expectedFile = ReleaseNotesSerializer.Serialize(CreateFile(releases: [expectedEntry]));
        var expectedEntryNotes = ReleaseNotesSerializer.Serialize(CreateFile(unreleased: [note]));

        // Act.
        var exitCode = Run("stamp", "--file", filePath, "--version", "1.0.5", "--date", "2026-01-05", "--entry-out", entryPath);

        // Assert.
        Assert.Equal(
            (0, expectedFile, expectedEntryNotes),
            (exitCode, File.ReadAllText(filePath), ReleaseNotesSerializer.Serialize(CreateFile(unreleased: ReadEntry(entryPath).Notes))));
    }

    [Fact]
    public void Run_StampThenApplyWithNoteAddedAfterBuild_KeepsDetailsAndLaterNote()
    {
        // Arrange.
        var stampedNote = CreateNoteWithDetails("Nieuw", "New");
        var laterNote = CreateNoteWithDetails("Later", "Later");
        var buildFilePath = WriteFile(CreateFile(unreleased: [stampedNote]));
        var entryPath = Path.Combine(_directory, "entry.json");
        Run("stamp", "--file", buildFilePath, "--version", "1.0.5", "--date", "2026-01-05", "--entry-out", entryPath);
        var filePath = WriteFile(CreateFile(unreleased: [stampedNote, laterNote]));
        var expectedFile = ReleaseNotesSerializer.Serialize(CreateFile(
            unreleased: [laterNote],
            releases: [new ReleaseNoteEntry("1.0.5", "2026-01-05", [stampedNote])]));

        // Act.
        var exitCode = Run("apply", "--file", filePath, "--entry", entryPath);

        // Assert.
        Assert.Equal((0, expectedFile), (exitCode, File.ReadAllText(filePath)));
    }

    [Fact]
    public void Run_StampInvalidDetails_ReturnsFailureAndWritesNothing()
    {
        // Arrange.
        var filePath = WriteFile(CreateFile(unreleased: [new LocalizedNote("Nieuw", "New", "Alleen Nederlands.")]));
        var original = File.ReadAllText(filePath);
        var entryPath = Path.Combine(_directory, "entry.json");

        // Act.
        var exitCode = Run("stamp", "--file", filePath, "--version", "1.0.5", "--date", "2026-01-05", "--entry-out", entryPath);

        // Assert.
        Assert.Equal(
            (1, original, false),
            (exitCode, File.ReadAllText(filePath), File.Exists(entryPath)));
    }

    [Fact]
    public void Run_ApplyInvalidDetails_ReturnsFailureAndLeavesFileUnchanged()
    {
        // Arrange.
        var filePath = WriteFile(CreateFile(unreleased: [new LocalizedNote("Nieuw", "New", "Alleen Nederlands.")]));
        var original = File.ReadAllText(filePath);
        var entryPath = Path.Combine(_directory, "entry.json");
        File.WriteAllText(entryPath, """{ "version": "1.0.5", "date": "2026-01-05", "notes": [ { "nl": "Nieuw", "en": "New" } ] }""");

        // Act.
        var exitCode = Run("apply", "--file", filePath, "--entry", entryPath);

        // Assert.
        Assert.Equal((1, original), (exitCode, File.ReadAllText(filePath)));
    }

    private int Run(params string[] arguments) =>
        ReleaseNotesCommands.Run(arguments, _error);

    private string WriteFile(ReleaseNotesFile file)
    {
        var path = Path.Combine(_directory, "notes.json");
        File.WriteAllText(path, ReleaseNotesSerializer.Serialize(file));
        return path;
    }

    private static ReleaseNoteEntry ReadEntry(string path) =>
        JsonSerializer.Deserialize<ReleaseNoteEntry>(
            File.ReadAllText(path),
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;

    private static LocalizedNote CreateNote(string nl, string en) =>
        new(nl, en);

    private static LocalizedNote CreateNoteWithDetails(string nl, string en) =>
        new(nl, en, nl + " uitleg.", en + " details.");

    private static ReleaseNotesFile CreateFile(
        IReadOnlyList<LocalizedNote>? unreleased = null,
        IReadOnlyList<ReleaseNoteEntry>? releases = null) =>
        new(unreleased ?? [], releases ?? []);
}
