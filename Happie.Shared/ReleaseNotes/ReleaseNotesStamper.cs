using System.Globalization;

namespace Happie.Shared.ReleaseNotes;

/// <summary>Moves unreleased notes into release entries and applies stamped entries to the data file.</summary>
public static class ReleaseNotesStamper
{
    /// <summary>
    /// Moves the unreleased notes into a new first entry. Returns the file unchanged and no entry when nothing was unreleased.
    /// </summary>
    /// <exception cref="InvalidOperationException">The file is invalid or the version already exists.</exception>
    public static StampResult Stamp(ReleaseNotesFile file, string version, DateOnly date)
    {
        var problems = file.Validate();
        if (problems.Count > 0)
            throw new InvalidOperationException($"The release notes file is invalid: {string.Join(" ", problems)}");

        if (file.Releases.Any(x => x.Version == version))
            throw new InvalidOperationException($"Version '{version}' already exists in the release notes file.");

        if (file.Unreleased.Count == 0)
            return new StampResult(file, null);

        var entry = new ReleaseNoteEntry(
            version,
            date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            file.Unreleased.ToList());

        var releases = new List<ReleaseNoteEntry> { entry };
        releases.AddRange(file.Releases);

        return new StampResult(new ReleaseNotesFile(new List<LocalizedNote>(), releases), entry);
    }

    /// <summary>
    /// Adds the entry as the newest entry and removes one occurrence of each of its notes from the unreleased list.
    /// Returns the file unchanged when the version already exists.
    /// </summary>
    public static ReleaseNotesFile Apply(ReleaseNotesFile file, ReleaseNoteEntry entry)
    {
        if (file.Releases.Any(x => x.Version == entry.Version))
            return file;

        var unreleased = file.Unreleased.ToList();
        foreach (var note in entry.Notes)
            unreleased.Remove(note);

        var releases = new List<ReleaseNoteEntry> { entry };
        releases.AddRange(file.Releases);

        return new ReleaseNotesFile(unreleased, releases);
    }
}
