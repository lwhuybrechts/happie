using Happie.Shared.ReleaseNotes;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Happie.Web.Services;

/// <summary>Decides once per app lifecycle whether the What's new modal must open.</summary>
public class WhatsNewService
{
    private readonly VersionTracker _versionTracker;
    private readonly ReleaseNotesService _releaseNotesService;
    private readonly IConfiguration _configuration;
    private readonly ILogger<WhatsNewService> _logger;
    private bool _hasChecked;

    public WhatsNewService(
        VersionTracker versionTracker,
        ReleaseNotesService releaseNotesService,
        IConfiguration configuration,
        ILogger<WhatsNewService> logger)
    {
        _versionTracker = versionTracker;
        _releaseNotesService = releaseNotesService;
        _configuration = configuration;
        _logger = logger;
    }

    /// <summary>
    /// Returns the previous version when there are release notes newer than it, otherwise null.
    /// Only the first call per app lifecycle does any work.
    /// </summary>
    public async Task<string?> CheckAsync()
    {
        if (_hasChecked)
            return null;

        // Set the flag immediately so a second call never repeats the check.
        _hasChecked = true;

        var previousVersion = await _versionTracker.GetPreviousVersionAsync();

        if (previousVersion is null)
            return null;

        var currentVersion = _configuration["AppVersion"];

        if (string.IsNullOrEmpty(currentVersion))
            return null;

        try
        {
            var releaseNotes = await _releaseNotesService.LoadAsync();
            var newEntries = WhatsNewSelector.GetNewEntries(releaseNotes, previousVersion, currentVersion);

            return newEntries.Count > 0 ? previousVersion : null;
        }
        catch (Exception exception)
        {
            _logger.LogWarning(exception, "Could not load the release notes for the What's new check.");
            return null;
        }
    }
}
