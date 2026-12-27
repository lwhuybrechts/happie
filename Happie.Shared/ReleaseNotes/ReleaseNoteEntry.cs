namespace Happie.Shared.ReleaseNotes;

/// <summary>A released version with its notes.</summary>
/// <param name="Version">The app version, for example 1.0.42.</param>
/// <param name="Date">The release date in ISO 8601 format (yyyy-MM-dd).</param>
/// <param name="Notes">The notes of this release.</param>
public sealed record ReleaseNoteEntry(string Version, string Date, IReadOnlyList<LocalizedNote> Notes);
