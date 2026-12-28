using System.Net.Http.Json;
using Happie.Shared.Contracts;
using Microsoft.Extensions.Configuration;

namespace Happie.Web.Services;

/// <summary>Reports the app version to the backend at most once per app lifecycle.</summary>
public class VersionTracker
{
    private readonly HttpClient _httpClient;
    private readonly IConnectivityService _connectivityService;
    private readonly IConfiguration _configuration;
    private bool _hasReported;
    private Task<string?>? _reportTask;

    public VersionTracker(
        HttpClient httpClient,
        IConnectivityService connectivityService,
        IConfiguration configuration)
    {
        _httpClient = httpClient;
        _connectivityService = connectivityService;
        _configuration = configuration;
    }

    /// <summary>Checks preconditions and fires a background version report if applicable.</summary>
    public void ReportVersionAsync()
    {
        if (_hasReported)
            return;

        if (!_connectivityService.IsOnline)
            return;

        var version = _configuration["AppVersion"];

        if (string.IsNullOrEmpty(version) || version == "1.0.0")
            return;

        // Set the flag immediately to guarantee at-most-once semantics.
        _hasReported = true;

        // Start the HTTP call without awaiting it and keep the task for GetPreviousVersionAsync.
        _reportTask = SendVersionAsync(version);
    }

    /// <summary>Returns the previous version from the report, or null when none was started or the report failed.</summary>
    public virtual Task<string?> GetPreviousVersionAsync() =>
        _reportTask ?? Task.FromResult<string?>(null);

    private async Task<string?> SendVersionAsync(string version)
    {
        try
        {
            using var cancellationTokenSource = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            var request = new ReportVersionRequest(version);
            var response = await _httpClient.PutAsJsonAsync("housemates/version", request, cancellationTokenSource.Token);

            if (response.StatusCode != System.Net.HttpStatusCode.OK)
                return null;

            var body = await response.Content.ReadFromJsonAsync<ReportVersionResponse>(cancellationTokenSource.Token);
            return body?.PreviousVersion;
        }
        catch
        {
            // Silently discard all exceptions, version reporting is best-effort.
            return null;
        }
    }
}
