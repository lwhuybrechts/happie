using System.Net.Http.Json;
using Happie.Shared.Contracts;

namespace Happie.Web.Services;

/// <summary>
/// Loads and saves the notification preferences of the signed-in person through the API.
/// The last loaded preferences stay in memory for the session. They are not cached in IndexedDB.
/// </summary>
public class NotificationPreferencesService
{
    private readonly HttpClient _httpClient;

    public NotificationPreferencesService(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    /// <summary>The preferences from the last successful load or save in this session, or null when none were loaded yet.</summary>
    public NotificationPreferencesResponse? LastLoaded { get; private set; }

    /// <summary>Loads the preferences from the API. Returns null when the request fails.</summary>
    public async Task<NotificationPreferencesResponse?> LoadAsync()
    {
        try
        {
            var response = await _httpClient.GetAsync("push/preferences");
            if (!response.IsSuccessStatusCode)
                return null;

            var preferences = await response.Content.ReadFromJsonAsync<NotificationPreferencesResponse>();
            if (preferences is not null)
                LastLoaded = preferences;

            return preferences;
        }
        catch (HttpRequestException)
        {
            return null;
        }
    }

    /// <summary>Saves the listed types and returns the full preferences. Returns null when the request fails.</summary>
    public async Task<NotificationPreferencesResponse?> UpdateAsync(IReadOnlyList<NotificationTypePreferenceDto> types)
    {
        try
        {
            var request = new UpdateNotificationPreferencesRequest(types);
            var response = await _httpClient.PutAsJsonAsync("push/preferences", request);
            if (!response.IsSuccessStatusCode)
                return null;

            var preferences = await response.Content.ReadFromJsonAsync<NotificationPreferencesResponse>();
            if (preferences is not null)
                LastLoaded = preferences;

            return preferences;
        }
        catch (HttpRequestException)
        {
            return null;
        }
    }
}
