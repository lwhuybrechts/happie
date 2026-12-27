using Happie.Shared.ReleaseNotes;

namespace Happie.Shared.Tests.ReleaseNotes;

/// <summary>A generated scenario for the apply property test.</summary>
/// <param name="File">The data file at apply time.</param>
/// <param name="Entry">The stamped entry to apply.</param>
/// <param name="LaterNotes">The notes added to unreleased after the build.</param>
public sealed record ApplyScenario(ReleaseNotesFile File, ReleaseNoteEntry Entry, IReadOnlyList<LocalizedNote> LaterNotes);
