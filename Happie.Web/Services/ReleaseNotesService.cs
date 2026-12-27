using Happie.Shared.ReleaseNotes;

namespace Happie.Web.Services;

/// <summary>Loads the static release notes file and keeps it in memory for the session.</summary>
public class ReleaseNotesService
{
    private const string ReleaseNotesPath = "release-notes.json";

    private readonly HttpClient _httpClient;

    private ReleaseNotesFile? _releaseNotes;

    public ReleaseNotesService(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    /// <summary>
    /// Returns the release notes. The first successful load is kept for the session.
    /// Failures (HTTP errors or malformed JSON) are thrown to the caller and are not remembered, so the next call retries.
    /// </summary>
    public virtual async Task<ReleaseNotesFile> LoadAsync(CancellationToken cancellationToken = default)
    {
        if (_releaseNotes is not null)
            return _releaseNotes;

        var json = await _httpClient.GetStringAsync(ReleaseNotesPath, cancellationToken);
        var releaseNotes = ReleaseNotesSerializer.Deserialize(json);

        _releaseNotes = releaseNotes;
        return releaseNotes;
    }
}
