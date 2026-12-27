using System.Globalization;

namespace Happie.Shared.ReleaseNotes;

/// <summary>The content of the release notes data file.</summary>
/// <param name="Unreleased">Notes for changes that are not released yet.</param>
/// <param name="Releases">The released entries.</param>
public sealed record ReleaseNotesFile(
    IReadOnlyList<LocalizedNote> Unreleased,
    IReadOnlyList<ReleaseNoteEntry> Releases)
{
    /// <summary>Returns the releases ordered by descending numeric version.</summary>
    public IReadOnlyList<ReleaseNoteEntry> GetOrderedReleases()
    {
        return Releases
            .OrderByDescending(x => ParseVersion(x.Version))
            .ToList();
    }

    /// <summary>Returns a list of problems. An empty list means the file is valid.</summary>
    public IReadOnlyList<string> Validate()
    {
        var problems = new List<string>();

        for (var index = 0; index < Unreleased.Count; index++)
            ValidateNote(Unreleased[index], $"Unreleased note {index + 1}", problems);

        foreach (var release in Releases)
        {
            if (!IsValidVersionFormat(release.Version))
                problems.Add($"Version '{release.Version}' is not a valid version (expected major.minor.patch or major.minor.build.revision).");

            if (!DateOnly.TryParseExact(release.Date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
                problems.Add($"Release '{release.Version}' has date '{release.Date}', which is not in ISO 8601 format (yyyy-MM-dd).");

            if (release.Notes is null || release.Notes.Count == 0)
            {
                problems.Add($"Release '{release.Version}' has no notes.");
                continue;
            }

            for (var index = 0; index < release.Notes.Count; index++)
                ValidateNote(release.Notes[index], $"Release '{release.Version}' note {index + 1}", problems);
        }

        var duplicateVersions = Releases
            .GroupBy(x => x.Version)
            .Where(x => x.Count() > 1)
            .Select(x => x.Key);

        foreach (var version in duplicateVersions)
            problems.Add($"Version '{version}' appears more than once.");

        return problems;
    }

    private static void ValidateNote(LocalizedNote? note, string description, List<string> problems)
    {
        if (string.IsNullOrWhiteSpace(note?.Nl))
            problems.Add($"{description} has no Dutch text.");

        if (string.IsNullOrWhiteSpace(note?.En))
            problems.Add($"{description} has no English text.");
    }

    private static bool IsValidVersionFormat(string? version)
    {
        if (string.IsNullOrEmpty(version))
            return false;

        var parts = version.Split('.');
        if (parts.Length < 3 || parts.Length > 4)
            return false;

        if (!parts.All(x => x.Length > 0 && x.All(char.IsAsciiDigit)))
            return false;

        return Version.TryParse(version, out _);
    }

    private static Version ParseVersion(string? version)
    {
        // Invalid versions sort last, because validation reports them separately.
        if (IsValidVersionFormat(version))
            return Version.Parse(version!);

        return new Version(0, 0);
    }
}
