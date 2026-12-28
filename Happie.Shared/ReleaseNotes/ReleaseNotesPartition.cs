namespace Happie.Shared.ReleaseNotes;

/// <summary>Release entries split by a version threshold.</summary>
/// <param name="NewEntries">The entries with a version greater than the threshold, newest first.</param>
/// <param name="PreviousEntries">The other entries, newest first.</param>
public sealed record ReleaseNotesPartition(
    IReadOnlyList<ReleaseNoteEntry> NewEntries,
    IReadOnlyList<ReleaseNoteEntry> PreviousEntries);
