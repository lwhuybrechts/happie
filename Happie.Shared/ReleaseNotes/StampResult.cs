namespace Happie.Shared.ReleaseNotes;

/// <summary>The outcome of stamping the unreleased notes.</summary>
/// <param name="File">The resulting file.</param>
/// <param name="Entry">The new entry, or null when nothing was unreleased.</param>
public sealed record StampResult(ReleaseNotesFile File, ReleaseNoteEntry? Entry);
