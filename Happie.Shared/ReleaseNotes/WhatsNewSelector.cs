namespace Happie.Shared.ReleaseNotes;

/// <summary>Selects the releases that are new to a housemate since the last reported app version.</summary>
public static class WhatsNewSelector
{
    /// <summary>
    /// Returns the releases with reportedVersion &lt; version &lt;= currentVersion, newest first.
    /// Returns an empty list when a version does not parse, or when currentVersion is not higher than reportedVersion.
    /// </summary>
    /// <param name="file">The release notes file.</param>
    /// <param name="reportedVersion">The version the housemate reported before, if any.</param>
    /// <param name="currentVersion">The version of the running app.</param>
    public static IReadOnlyList<ReleaseNoteEntry> GetNewEntries(ReleaseNotesFile file, string? reportedVersion, string currentVersion)
    {
        if (!Version.TryParse(reportedVersion, out var reported) || !Version.TryParse(currentVersion, out var current))
            return [];

        if (reported >= current)
            return [];

        return file.Partition(reportedVersion!).NewEntries
            .Where(x => Version.TryParse(x.Version, out var version) && version <= current)
            .ToList();
    }
}
