using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Happie.Shared.Contracts;
using Happie.Shared.Domain;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace Happie.Web.Services.Caching;

/// <summary>Central API facade providing stale-while-revalidate caching for reads and offline queueing for writes.</summary>
public class CachedApiClient : ICachedApiClient
{
    private readonly ICacheStore _cacheStore;
    private readonly IMutationQueue _mutationQueue;
    private readonly IConnectivityService _connectivityService;
    private readonly HttpClient _httpClient;
    private readonly IJSRuntime _jsRuntime;
    private readonly NavigationManager _navigationManager;
    private readonly SessionService _sessionService;

    private bool _savedDishesPrePopulated;

    public event Action<DayPlanResponse>? OnDayPlanUpdated;
    public event Action<DateOnly, CalendarResponse>? OnCalendarUpdated;
    public event Action<IReadOnlyList<SavedDishDto>>? OnSavedDishesUpdated;
    public event Action<IReadOnlyList<GuestDto>>? OnGuestsUpdated;

    public bool IsColdCacheFetch { get; private set; }
    public bool HasLoadError { get; private set; }

    public CachedApiClient(
        ICacheStore cacheStore,
        IMutationQueue mutationQueue,
        IConnectivityService connectivityService,
        HttpClient httpClient,
        IJSRuntime jsRuntime,
        NavigationManager navigationManager,
        SessionService sessionService)
    {
        _cacheStore = cacheStore;
        _mutationQueue = mutationQueue;
        _connectivityService = connectivityService;
        _httpClient = httpClient;
        _jsRuntime = jsRuntime;
        _navigationManager = navigationManager;
        _sessionService = sessionService;
    }

    public async Task<DayPlanFetchResult> GetDayPlanAsync(string date)
    {
        var householdId = await GetHouseholdIdAsync();
        if (householdId is null)
        {
            await RedirectToLoginAsync();
            return new DayPlanFetchResult(null, false, false, null);
        }

        var cached = await _cacheStore.GetDayPlanAsync(householdId, date);

        if (cached is not null)
        {
            // Stale-while-revalidate: return cached immediately, background refresh if online.
            var cachedResponse = JsonSerializer.Deserialize<DayPlanResponse>(cached.ResponseJson);

            Task? backgroundRefreshTask = null;
            if (_connectivityService.IsOnline)
                backgroundRefreshTask = BackgroundRefreshDayPlanAsync(householdId, date, cached.ResponseJson);

            TriggerSavedDishesPrePopulation(householdId);
            return new DayPlanFetchResult(cachedResponse, false, false, backgroundRefreshTask);
        }

        // Cold cache path.
        if (!_connectivityService.IsOnline)
            return new DayPlanFetchResult(null, true, false, null);

        var hasLoadError = false;
        var (data, isForbidden) = await FetchAndCacheDayPlanWithStatusAsync(householdId, date);
        if (data is null)
            hasLoadError = true;

        TriggerSavedDishesPrePopulation(householdId);
        return new DayPlanFetchResult(data, true, hasLoadError, null, isForbidden);
    }

    public async Task<DayPlanResponse?> RetryDayPlanAsync(string date)
    {
        var householdId = await GetHouseholdIdAsync();
        if (householdId is null)
        {
            await RedirectToLoginAsync();
            return null;
        }

        return await FetchAndCacheDayPlanAsync(householdId, date);
    }

    public async Task<CalendarFetchResult> GetCalendarAsync(DateOnly viewedMonth)
    {
        var householdId = await GetHouseholdIdAsync();
        if (householdId is null)
        {
            await RedirectToLoginAsync();
            return new CalendarFetchResult(null, false, false, null);
        }

        var month = viewedMonth.ToString("yyyy-MM");
        var cached = await _cacheStore.GetCalendarAsync(householdId, month);

        if (cached is not null)
        {
            // Stale-while-revalidate: return cached immediately, background refresh if online.
            var cachedResponse = JsonSerializer.Deserialize<CalendarResponse>(cached.ResponseJson);

            Task? backgroundRefreshTask = null;
            if (_connectivityService.IsOnline)
                backgroundRefreshTask = BackgroundRefreshCalendarAsync(householdId, viewedMonth, month, cached.ResponseJson);

            return new CalendarFetchResult(cachedResponse, false, false, backgroundRefreshTask);
        }

        // Cold cache path.
        if (!_connectivityService.IsOnline)
            return new CalendarFetchResult(null, true, false, null);

        var hasLoadError = false;
        var data = await FetchAndCacheCalendarAsync(householdId, viewedMonth, month);
        if (data is null)
            hasLoadError = true;

        return new CalendarFetchResult(data, true, hasLoadError, null);
    }

    public async Task<CalendarResponse?> RetryCalendarAsync(DateOnly viewedMonth)
    {
        var householdId = await GetHouseholdIdAsync();
        if (householdId is null)
        {
            await RedirectToLoginAsync();
            return null;
        }

        var month = viewedMonth.ToString("yyyy-MM");
        return await FetchAndCacheCalendarAsync(householdId, viewedMonth, month);
    }

    public async Task<SavedDishesFetchResult> GetSavedDishesAsync()
    {
        var householdId = await GetHouseholdIdAsync();
        if (householdId is null)
        {
            await RedirectToLoginAsync();
            return new SavedDishesFetchResult(null, false, false);
        }

        var cached = await _cacheStore.GetSavedDishesAsync(householdId);

        if (cached is not null)
        {
            // Stale-while-revalidate: return cached immediately, background refresh if online.
            var cachedDishes = JsonSerializer.Deserialize<IReadOnlyList<SavedDishDto>>(cached.ResponseJson);

            if (_connectivityService.IsOnline)
                _ = BackgroundRefreshSavedDishesAsync(householdId, cached.ResponseJson);

            return new SavedDishesFetchResult(cachedDishes, false, false);
        }

        // Cold cache path.
        if (!_connectivityService.IsOnline)
            return new SavedDishesFetchResult(null, true, false);

        var dishes = await FetchAndCacheSavedDishesAsync(householdId);
        if (dishes is null)
            return new SavedDishesFetchResult(null, false, true);

        return new SavedDishesFetchResult(dishes, false, false);
    }

    public async Task RefreshSavedDishesCacheAsync()
    {
        var householdId = await GetHouseholdIdAsync();
        if (householdId is null)
            return;

        try
        {
            var response = await _httpClient.GetAsync("saved-dishes");

            if (!response.IsSuccessStatusCode)
            {
                // Refetch failed: delete the cache entry so next access triggers a fresh fetch.
                await _cacheStore.DeleteSavedDishesAsync(householdId);
                return;
            }

            var json = await response.Content.ReadAsStringAsync();
            await _cacheStore.PutSavedDishesAsync(householdId, json);

            var dishes = JsonSerializer.Deserialize<IReadOnlyList<SavedDishDto>>(json);
            if (dishes is not null)
                OnSavedDishesUpdated?.Invoke(dishes);
        }
        catch
        {
            // Network error: delete cache entry so next access triggers fresh fetch.
            await _cacheStore.DeleteSavedDishesAsync(householdId);
        }
    }

    public async Task<bool> SaveAttendanceAsync(string date, Guid housemateId, AttendanceStatus status)
    {
        var householdId = await GetHouseholdIdAsync();
        if (householdId is null)
            return false;

        var url = $"days/{date}/attendance/{housemateId}";
        var request = new UpdateAttendanceRequest(status);

        if (_connectivityService.IsOnline)
        {
            var response = await _httpClient.PutAsJsonAsync(url, request);
            if (!response.IsSuccessStatusCode)
                return false;

            // Update day plan cache if entry exists.
            await ApplyAttendanceOptimisticUpdate(householdId, date, housemateId, status);

            // Update calendar cache in-place if entry exists.
            await UpdateCalendarOnAttendanceChange(householdId, date, housemateId, status);

            return true;
        }

        // Offline: enqueue mutation and apply optimistic update.
        await EnqueueMutationAsync(householdId, "PUT", url, JsonSerializer.Serialize(request), date, "attendance");
        await ApplyAttendanceOptimisticUpdate(householdId, date, housemateId, status);
        await UpdateCalendarOnAttendanceChange(householdId, date, housemateId, status);

        return true;
    }

    public async Task<bool> SaveDishAsync(string date, string? description, int? dinnerTimeHour, int? dinnerTimeMinute, int timezoneOffsetMinutes, IReadOnlyList<Guid>? savedDishIds = null, string? resolvedDescription = null)
    {
        var householdId = await GetHouseholdIdAsync();
        if (householdId is null)
            return false;

        var url = $"days/{date}/dish";

        // When savedDishIds is provided, send null description; otherwise send the description.
        var requestDescription = savedDishIds is not null && savedDishIds.Count > 0 ? null : description;
        var requestSavedDishIds = savedDishIds is not null && savedDishIds.Count > 0 ? savedDishIds : null;
        var request = new UpdateDishRequest(requestDescription, dinnerTimeHour, dinnerTimeMinute, timezoneOffsetMinutes, requestSavedDishIds);

        // Determine the display description for optimistic cache update.
        var cacheDescription = savedDishIds is not null && savedDishIds.Count > 0
            ? resolvedDescription ?? string.Empty
            : description ?? string.Empty;
        var cacheSavedDishIds = requestSavedDishIds;

        if (_connectivityService.IsOnline)
        {
            var response = await _httpClient.PutAsJsonAsync(url, request);
            if (!response.IsSuccessStatusCode)
                return false;

            // Update day plan cache if entry exists.
            await ApplyDishOptimisticUpdate(householdId, date, cacheDescription, dinnerTimeHour, dinnerTimeMinute, cacheSavedDishIds);
            return true;
        }

        // Offline: enqueue mutation and apply optimistic update.
        await EnqueueMutationAsync(householdId, "PUT", url, JsonSerializer.Serialize(request), date, "dish");
        await ApplyDishOptimisticUpdate(householdId, date, cacheDescription, dinnerTimeHour, dinnerTimeMinute, cacheSavedDishIds);

        return true;
    }

    public async Task<bool> DeleteDishAsync(string date)
    {
        var householdId = await GetHouseholdIdAsync();
        if (householdId is null)
            return false;

        var url = $"days/{date}/dish";

        if (_connectivityService.IsOnline)
        {
            var response = await _httpClient.DeleteAsync(url);
            if (!response.IsSuccessStatusCode)
                return false;

            // Update day plan cache if entry exists.
            await ApplyDishDeleteOptimisticUpdate(householdId, date);
            return true;
        }

        // Offline: enqueue mutation and apply optimistic update.
        await EnqueueMutationAsync(householdId, "DELETE", url, null, date, "dish");
        await ApplyDishDeleteOptimisticUpdate(householdId, date);

        return true;
    }

    public async Task<bool> SaveChefStatusAsync(string date, Guid housemateId, bool isChef)
    {
        var householdId = await GetHouseholdIdAsync();
        if (householdId is null)
            return false;

        var url = $"days/{date}/chef/{housemateId}";
        var request = new UpdateChefStatusRequest(isChef);

        if (_connectivityService.IsOnline)
        {
            var response = await _httpClient.PutAsJsonAsync(url, request);
            if (!response.IsSuccessStatusCode)
                return false;

            // Update day plan cache if entry exists.
            await ApplyChefOptimisticUpdate(householdId, date, housemateId, isChef);
            return true;
        }

        // Offline: enqueue mutation and apply optimistic update.
        await EnqueueMutationAsync(householdId, "PUT", url, JsonSerializer.Serialize(request), date, "attendance");
        await ApplyChefOptimisticUpdate(householdId, date, housemateId, isChef);

        return true;
    }

    public async Task<bool> SaveCommentAsync(string date, Guid housemateId, string text)
    {
        var householdId = await GetHouseholdIdAsync();
        if (householdId is null)
            return false;

        var url = $"days/{date}/comments/{housemateId}";
        var body = JsonSerializer.Serialize(new { text });

        if (_connectivityService.IsOnline)
        {
            var response = await _httpClient.PutAsJsonAsync(url, new { text });
            if (!response.IsSuccessStatusCode)
                return false;

            // Update day plan cache if entry exists.
            await ApplyCommentOptimisticUpdate(householdId, date, housemateId, text);
            return true;
        }

        // Offline: enqueue mutation and apply optimistic update.
        await EnqueueMutationAsync(householdId, "PUT", url, body, date, "comment");
        await ApplyCommentOptimisticUpdate(householdId, date, housemateId, text);

        return true;
    }

    public async Task<bool> DeleteCommentAsync(string date, Guid housemateId)
    {
        var householdId = await GetHouseholdIdAsync();
        if (householdId is null)
            return false;

        var url = $"days/{date}/comments/{housemateId}";

        if (_connectivityService.IsOnline)
        {
            var response = await _httpClient.DeleteAsync(url);
            if (!response.IsSuccessStatusCode)
                return false;

            // Update day plan cache if entry exists.
            await ApplyCommentDeleteOptimisticUpdate(householdId, date, housemateId);
            return true;
        }

        // Offline: enqueue mutation and apply optimistic update.
        await EnqueueMutationAsync(householdId, "DELETE", url, null, date, "comment");
        await ApplyCommentDeleteOptimisticUpdate(householdId, date, housemateId);

        return true;
    }

    public async Task<GuestsFetchResult> GetGuestsAsync()
    {
        var householdId = await GetHouseholdIdAsync();
        if (householdId is null)
        {
            await RedirectToLoginAsync();
            return new GuestsFetchResult(null, false, false);
        }

        var cached = await _cacheStore.GetGuestsAsync(householdId);

        if (cached is not null)
        {
            // Stale-while-revalidate: return cached immediately, background refresh if online.
            var cachedGuests = JsonSerializer.Deserialize<IReadOnlyList<GuestDto>>(cached.ResponseJson);

            if (_connectivityService.IsOnline)
                _ = BackgroundRefreshGuestsAsync(householdId, cached.ResponseJson);

            return new GuestsFetchResult(cachedGuests, false, false);
        }

        // Cold cache path.
        if (!_connectivityService.IsOnline)
            return new GuestsFetchResult(null, true, false);

        var guests = await FetchAndCacheGuestsAsync(householdId);
        if (guests is null)
            return new GuestsFetchResult(null, false, true);

        return new GuestsFetchResult(guests, false, false);
    }

    public async Task RefreshGuestsCacheAsync()
    {
        var householdId = await GetHouseholdIdAsync();
        if (householdId is null)
            return;

        try
        {
            var response = await _httpClient.GetAsync("guests");

            if (!response.IsSuccessStatusCode)
            {
                // Refetch failed: delete the cache entry so next access triggers a fresh fetch.
                await _cacheStore.DeleteGuestsAsync(householdId);
                return;
            }

            var json = await response.Content.ReadAsStringAsync();
            await _cacheStore.PutGuestsAsync(householdId, json);

            var guests = JsonSerializer.Deserialize<IReadOnlyList<GuestDto>>(json);
            if (guests is not null)
                OnGuestsUpdated?.Invoke(guests);
        }
        catch
        {
            // Network error: delete cache entry so next access triggers fresh fetch.
            await _cacheStore.DeleteGuestsAsync(householdId);
        }
    }

    public async Task<GuestMutationResult> CreateGuestAsync(string name, string? password)
    {
        return await SendGuestMutationAsync(() => _httpClient.PostAsJsonAsync("guests", new AddGuestRequest(name, password)));
    }

    public async Task<GuestMutationResult> UpdateGuestAsync(Guid guestId, string? name, string? color)
    {
        return await SendGuestMutationAsync(() => _httpClient.PutAsJsonAsync($"guests/{guestId}", new UpdateGuestRequest(name, color)));
    }

    public async Task<GuestMutationResult> UpdateGuestPasswordAsync(Guid guestId, string password)
    {
        return await SendGuestMutationAsync(() => _httpClient.PutAsJsonAsync($"guests/{guestId}/password", new UpdateGuestPasswordRequest(password)));
    }

    public async Task<bool> ReorderGuestsAsync(IReadOnlyList<Guid> orderedIds)
    {
        return await SendGuestListMutationAsync(() => _httpClient.PostAsJsonAsync("guests/reorder", new ReorderGuestsRequest(orderedIds.ToList())));
    }

    public async Task<bool> DeleteGuestAsync(Guid guestId)
    {
        return await SendGuestListMutationAsync(() => _httpClient.DeleteAsync($"guests/{guestId}"));
    }

    public async Task<bool> AddGuestToDayAsync(string date, Guid guestId)
    {
        var request = new AddDayGuestRequest(guestId);

        return await SendDayGuestMutationAsync(
            date,
            HttpMethod.Post,
            $"days/{date}/guests",
            request,
            householdId => ApplyGuestAddOptimisticUpdate(householdId, date, guestId));
    }

    public async Task<bool> RemoveGuestFromDayAsync(string date, Guid guestId)
    {
        return await SendDayGuestMutationAsync(
            date,
            HttpMethod.Delete,
            $"days/{date}/guests/{guestId}",
            null,
            householdId => ApplyGuestRemoveOptimisticUpdate(householdId, date, guestId));
    }

    public async Task<bool> SaveGuestChefStatusAsync(string date, Guid guestId, bool isChef)
    {
        var request = new UpdateGuestChefRequest(isChef);

        return await SendDayGuestMutationAsync(
            date,
            HttpMethod.Put,
            $"days/{date}/guests/{guestId}/chef",
            request,
            householdId => ApplyGuestChefOptimisticUpdate(householdId, date, guestId, isChef));
    }

    public async Task<bool> SaveGuestStatusAsync(string date, Guid guestId, AttendanceStatus status)
    {
        var request = new UpdateGuestStatusRequest(status);

        return await SendDayGuestMutationAsync(
            date,
            HttpMethod.Put,
            $"days/{date}/guests/{guestId}/status",
            request,
            householdId => ApplyGuestStatusOptimisticUpdate(householdId, date, guestId, status));
    }

    private async Task<GuestMutationResult> SendGuestMutationAsync(Func<Task<HttpResponseMessage>> send)
    {
        var householdId = await GetHouseholdIdAsync();
        if (householdId is null || !_connectivityService.IsOnline)
            return new GuestMutationResult(false, null, null, null);

        try
        {
            var response = await send();

            if (!response.IsSuccessStatusCode)
            {
                var error = await ReadApiErrorAsync(response);
                return new GuestMutationResult(false, null, error?.Code, error?.Error);
            }

            var guest = await response.Content.ReadFromJsonAsync<GuestDto>();
            await RefreshGuestsCacheAsync();
            return new GuestMutationResult(true, guest, null, null);
        }
        catch
        {
            return new GuestMutationResult(false, null, null, null);
        }
    }

    private async Task<bool> SendGuestListMutationAsync(Func<Task<HttpResponseMessage>> send)
    {
        var householdId = await GetHouseholdIdAsync();
        if (householdId is null || !_connectivityService.IsOnline)
            return false;

        try
        {
            var response = await send();
            if (!response.IsSuccessStatusCode)
                return false;

            await RefreshGuestsCacheAsync();
            return true;
        }
        catch
        {
            return false;
        }
    }

    private async Task<bool> SendDayGuestMutationAsync(string date, HttpMethod method, string url, object? request, Func<string, Task> applyOptimisticUpdate)
    {
        var householdId = await GetHouseholdIdAsync();
        if (householdId is null)
            return false;

        if (!_connectivityService.IsOnline)
        {
            // Offline: enqueue mutation and apply optimistic update, like the other day plan mutations.
            var body = request is null ? null : JsonSerializer.Serialize(request, request.GetType());
            await EnqueueMutationAsync(householdId, method.Method, url, body, date, "attendance");
            await applyOptimisticUpdate(householdId);
            return true;
        }

        try
        {
            using var message = new HttpRequestMessage(method, url);
            if (request is not null)
                message.Content = JsonContent.Create(request, request.GetType());

            var response = await _httpClient.SendAsync(message);
            if (!response.IsSuccessStatusCode)
                return false;

            // The cached day plan and the calendar month no longer match the server, so refetch the day plan and drop the month.
            await FetchAndCacheDayPlanAsync(householdId, date);
            var month = DateOnly.ParseExact(date, "yyyy-MM-dd").ToString("yyyy-MM");
            await _cacheStore.DeleteCalendarAsync(householdId, month);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static async Task<ApiErrorResponse?> ReadApiErrorAsync(HttpResponseMessage response)
    {
        try
        {
            return await response.Content.ReadFromJsonAsync<ApiErrorResponse>();
        }
        catch
        {
            return null;
        }
    }

    private async Task<IReadOnlyList<GuestDto>?> FetchAndCacheGuestsAsync(string householdId)
    {
        try
        {
            var response = await _httpClient.GetAsync("guests");

            if (response.StatusCode == HttpStatusCode.Unauthorized)
            {
                await ClearSessionAndRedirectAsync(householdId);
                return null;
            }

            if (!response.IsSuccessStatusCode)
                return null;

            var json = await response.Content.ReadAsStringAsync();
            await _cacheStore.PutGuestsAsync(householdId, json);
            return JsonSerializer.Deserialize<IReadOnlyList<GuestDto>>(json);
        }
        catch
        {
            return null;
        }
    }

    private async Task BackgroundRefreshGuestsAsync(string householdId, string previousJson)
    {
        try
        {
            var response = await _httpClient.GetAsync("guests");

            if (response.StatusCode == HttpStatusCode.Unauthorized)
            {
                await ClearSessionAndRedirectAsync(householdId);
                return;
            }

            if (!response.IsSuccessStatusCode)
                return;

            var freshJson = await response.Content.ReadAsStringAsync();

            if (freshJson == previousJson)
            {
                // Identical data: just update the timestamp.
                await _cacheStore.PutGuestsAsync(householdId, previousJson);
                return;
            }

            // Data changed: update cache and notify subscribers.
            await _cacheStore.PutGuestsAsync(householdId, freshJson);

            var freshGuests = JsonSerializer.Deserialize<IReadOnlyList<GuestDto>>(freshJson);
            if (freshGuests is not null)
                OnGuestsUpdated?.Invoke(freshGuests);
        }
        catch
        {
            // Network error or unexpected failure: retain the cached data silently.
        }
    }

    private async Task<DayPlanResponse?> FetchAndCacheDayPlanAsync(string householdId, string date)
    {
        var (data, _) = await FetchAndCacheDayPlanWithStatusAsync(householdId, date);
        return data;
    }

    // Fetches the day plan and reports whether the server answered 403 (the day is not available to this session).
    private async Task<(DayPlanResponse? Data, bool IsForbidden)> FetchAndCacheDayPlanWithStatusAsync(string householdId, string date)
    {
        try
        {
            var response = await _httpClient.GetAsync($"days/{date}");

            if (response.StatusCode == HttpStatusCode.Unauthorized)
            {
                await ClearSessionAndRedirectAsync(householdId);
                return (null, false);
            }

            if (response.StatusCode == HttpStatusCode.Forbidden)
                return (null, true);

            if (!response.IsSuccessStatusCode)
                return (null, false);

            var json = await response.Content.ReadAsStringAsync();
            await _cacheStore.PutDayPlanAsync(householdId, date, json);
            return (JsonSerializer.Deserialize<DayPlanResponse>(json), false);
        }
        catch
        {
            return (null, false);
        }
    }

    private async Task<CalendarResponse?> FetchAndCacheCalendarAsync(string householdId, DateOnly viewedMonth, string month)
    {
        try
        {
            var (startDate, endDate) = CalendarGridService.GetVisibleDateRange(viewedMonth);
            var response = await _httpClient.GetAsync($"days?from={startDate:yyyy-MM-dd}&to={endDate:yyyy-MM-dd}");

            if (response.StatusCode == HttpStatusCode.Unauthorized)
            {
                await ClearSessionAndRedirectAsync(householdId);
                return null;
            }

            if (!response.IsSuccessStatusCode)
                return null;

            var json = await response.Content.ReadAsStringAsync();
            await _cacheStore.PutCalendarAsync(householdId, month, json, viewedMonth.ToString("yyyy-MM"));
            return JsonSerializer.Deserialize<CalendarResponse>(json);
        }
        catch
        {
            return null;
        }
    }

    private async Task BackgroundRefreshDayPlanAsync(string householdId, string date, string previousJson)
    {
        try
        {
            var response = await _httpClient.GetAsync($"days/{date}");

            if (response.StatusCode == HttpStatusCode.Unauthorized)
            {
                await ClearSessionAndRedirectAsync(householdId);
                return;
            }

            if (!response.IsSuccessStatusCode)
                return;

            var freshJson = await response.Content.ReadAsStringAsync();

            // Compare against the current cache state, not the original snapshot.
            // An optimistic update may have written newer data while this request was in-flight.
            var currentCached = await _cacheStore.GetDayPlanAsync(householdId, date);
            var currentJson = currentCached?.ResponseJson;

            if (freshJson == currentJson)
                return;

            // Only update cache and notify if no optimistic update has occurred since we started.
            // If the cache still matches what we originally read, it's safe to overwrite.
            if (currentJson == previousJson)
            {
                await _cacheStore.PutDayPlanAsync(householdId, date, freshJson);

                var freshResponse = JsonSerializer.Deserialize<DayPlanResponse>(freshJson);
                if (freshResponse is not null)
                    OnDayPlanUpdated?.Invoke(freshResponse);
            }
        }
        catch
        {
            // Network error or timeout: retain cached data silently.
        }
    }

    private async Task BackgroundRefreshCalendarAsync(string householdId, DateOnly viewedMonth, string month, string previousJson)
    {
        try
        {
            var (startDate, endDate) = CalendarGridService.GetVisibleDateRange(viewedMonth);
            var response = await _httpClient.GetAsync($"days?from={startDate:yyyy-MM-dd}&to={endDate:yyyy-MM-dd}");

            if (response.StatusCode == HttpStatusCode.Unauthorized)
            {
                await ClearSessionAndRedirectAsync(householdId);
                return;
            }

            if (!response.IsSuccessStatusCode)
                return;

            var freshJson = await response.Content.ReadAsStringAsync();

            // Compare against the current cache state, not the original snapshot.
            // An optimistic update may have written newer data while this request was in-flight.
            var currentCached = await _cacheStore.GetCalendarAsync(householdId, month);
            var currentJson = currentCached?.ResponseJson;

            if (freshJson == currentJson)
                return;

            // Only update cache and notify if no optimistic update has occurred since we started.
            if (currentJson == previousJson)
            {
                await _cacheStore.PutCalendarAsync(householdId, month, freshJson, viewedMonth.ToString("yyyy-MM"));

                var freshResponse = JsonSerializer.Deserialize<CalendarResponse>(freshJson);
                if (freshResponse is not null)
                    OnCalendarUpdated?.Invoke(viewedMonth, freshResponse);
            }
        }
        catch
        {
            // Network error or timeout: retain cached data silently.
        }
    }

    private async Task<IReadOnlyList<SavedDishDto>?> FetchAndCacheSavedDishesAsync(string householdId)
    {
        try
        {
            var response = await _httpClient.GetAsync("saved-dishes");

            if (response.StatusCode == HttpStatusCode.Unauthorized)
            {
                await ClearSessionAndRedirectAsync(householdId);
                return null;
            }

            if (!response.IsSuccessStatusCode)
                return null;

            var json = await response.Content.ReadAsStringAsync();
            await _cacheStore.PutSavedDishesAsync(householdId, json);
            return JsonSerializer.Deserialize<IReadOnlyList<SavedDishDto>>(json);
        }
        catch
        {
            return null;
        }
    }

    private async Task BackgroundRefreshSavedDishesAsync(string householdId, string previousJson)
    {
        try
        {
            var response = await _httpClient.GetAsync("saved-dishes");

            if (response.StatusCode == HttpStatusCode.Unauthorized)
            {
                await ClearSessionAndRedirectAsync(householdId);
                return;
            }

            if (!response.IsSuccessStatusCode)
                return;

            var freshJson = await response.Content.ReadAsStringAsync();

            if (freshJson == previousJson)
            {
                // Identical data: just update the timestamp.
                await _cacheStore.PutSavedDishesAsync(householdId, previousJson);
                return;
            }

            // Data changed: update cache and notify subscribers.
            await _cacheStore.PutSavedDishesAsync(householdId, freshJson);

            var freshDishes = JsonSerializer.Deserialize<IReadOnlyList<SavedDishDto>>(freshJson);
            if (freshDishes is not null)
                OnSavedDishesUpdated?.Invoke(freshDishes);
        }
        catch (HttpRequestException)
        {
            // Network failure: retain existing cache, no UI change.
        }
        catch
        {
            // Any other unexpected error: retain existing cache to avoid unobserved task exceptions.
        }
    }

    private void TriggerSavedDishesPrePopulation(string householdId)
    {
        if (_savedDishesPrePopulated)
            return;

        _savedDishesPrePopulated = true;

        // Fire-and-forget: do not block DayPlan page render.
        _ = PrePopulateSavedDishesAsync(householdId);
    }

    private async Task PrePopulateSavedDishesAsync(string householdId)
    {
        try
        {
            // Guest sessions cannot access saved dishes.
            if (await IsGuestSessionAsync())
                return;

            // Only pre-populate if no cache entry exists yet.
            var existing = await _cacheStore.GetSavedDishesAsync(householdId);
            if (existing is not null)
                return;

            // Only fetch if online.
            if (!_connectivityService.IsOnline)
                return;

            await FetchAndCacheSavedDishesAsync(householdId);
        }
        catch
        {
            // Pre-population failure must not show any error (Requirement 6.2).
        }
    }

    private async Task ApplyAttendanceOptimisticUpdate(string householdId, string date, Guid housemateId, AttendanceStatus status)
    {
        var dayPlan = await GetCachedDayPlanAsync(householdId, date);
        if (dayPlan is null)
            return;

        var updatedAttendance = dayPlan.Attendance
            .Select(x => x.HousemateId == housemateId ? x with { Status = status } : x)
            .ToList();

        await SaveDayPlanUpdateAsync(householdId, date, dayPlan with { Attendance = updatedAttendance });
    }

    private async Task UpdateCalendarOnAttendanceChange(string householdId, string date, Guid housemateId, AttendanceStatus status)
    {
        var parsedDate = DateOnly.ParseExact(date, "yyyy-MM-dd");
        var month = parsedDate.ToString("yyyy-MM");

        var cached = await _cacheStore.GetCalendarAsync(householdId, month);
        if (cached is null)
            return;

        var calendar = JsonSerializer.Deserialize<CalendarResponse>(cached.ResponseJson);
        if (calendar is null)
            return;

        // Get the housemate color from the day plan cache if available.
        var dayPlan = await GetCachedDayPlanAsync(householdId, date);
        if (dayPlan is null)
            return;

        var housemate = dayPlan.Attendance.FirstOrDefault(x => x.HousemateId == housemateId);
        if (housemate is null)
            return;

        var updatedDays = calendar.Days.Select(x =>
        {
            if (x.Date != parsedDate)
                return x;

            var colors = x.EatingInColors.ToList();

            if (status == AttendanceStatus.EatingIn)
            {
                if (!colors.Contains(housemate.Color))
                    colors.Add(housemate.Color);
            }
            else
            {
                colors.Remove(housemate.Color);
            }

            return x with { EatingInColors = colors };
        }).ToList();

        var updatedCalendar = calendar with { Days = updatedDays };
        var updatedJson = JsonSerializer.Serialize(updatedCalendar);
        await _cacheStore.PutCalendarAsync(householdId, month, updatedJson, month);
    }

    private async Task ApplyGuestAddOptimisticUpdate(string householdId, string date, Guid guestId)
    {
        var dayPlan = await GetCachedDayPlanAsync(householdId, date);
        if (dayPlan is null)
            return;

        var guestAttendance = dayPlan.GuestAttendance ?? new List<AttendanceDto>();
        if (guestAttendance.Any(x => x.HousemateId == guestId))
            return;

        var guest = await FindGuestProfileAsync(householdId, guestId);
        if (guest is null)
            return;

        var updatedGuestAttendance = guestAttendance
            .Append(new AttendanceDto(guestId, guest.Name, guest.Color, AttendanceStatus.EatingIn, false))
            .ToList();

        await SaveDayPlanUpdateAsync(householdId, date, dayPlan with { GuestAttendance = updatedGuestAttendance });
        await UpdateCalendarColorAsync(householdId, date, guest.Color, true);
    }

    private async Task ApplyGuestRemoveOptimisticUpdate(string householdId, string date, Guid guestId)
    {
        var dayPlan = await GetCachedDayPlanAsync(householdId, date);
        if (dayPlan is null)
            return;

        var guestAttendance = dayPlan.GuestAttendance ?? new List<AttendanceDto>();
        var removed = guestAttendance.FirstOrDefault(x => x.HousemateId == guestId);

        // Removing a guest from the day also removes the guest's comment, like the server does.
        var updatedDayPlan = dayPlan with
        {
            GuestAttendance = guestAttendance.Where(x => x.HousemateId != guestId).ToList(),
            Comments = dayPlan.Comments.Where(x => x.HousemateId != guestId).ToList()
        };

        await SaveDayPlanUpdateAsync(householdId, date, updatedDayPlan);

        if (removed is not null)
            await UpdateCalendarColorAsync(householdId, date, removed.Color, false);
    }

    private async Task ApplyGuestStatusOptimisticUpdate(string householdId, string date, Guid guestId, AttendanceStatus status)
    {
        var dayPlan = await GetCachedDayPlanAsync(householdId, date);
        var guest = dayPlan?.GuestAttendance?.FirstOrDefault(x => x.HousemateId == guestId);
        if (dayPlan?.GuestAttendance is null || guest is null)
            return;

        var updatedGuestAttendance = dayPlan.GuestAttendance
            .Select(x => x.HousemateId == guestId ? x with { Status = status } : x)
            .ToList();

        await SaveDayPlanUpdateAsync(householdId, date, dayPlan with { GuestAttendance = updatedGuestAttendance });
        await UpdateCalendarColorAsync(householdId, date, guest.Color, status == AttendanceStatus.EatingIn);
    }

    private async Task ApplyGuestChefOptimisticUpdate(string householdId, string date, Guid guestId, bool isChef)
    {
        var dayPlan = await GetCachedDayPlanAsync(householdId, date);
        if (dayPlan?.GuestAttendance is null)
            return;

        var updatedGuestAttendance = dayPlan.GuestAttendance
            .Select(x => x.HousemateId == guestId ? x with { IsChef = isChef } : x)
            .ToList();

        await SaveDayPlanUpdateAsync(householdId, date, dayPlan with { GuestAttendance = updatedGuestAttendance });
    }

    private async Task UpdateCalendarColorAsync(string householdId, string date, string color, bool isEatingIn)
    {
        var parsedDate = DateOnly.ParseExact(date, "yyyy-MM-dd");
        var month = parsedDate.ToString("yyyy-MM");

        var cached = await _cacheStore.GetCalendarAsync(householdId, month);
        if (cached is null)
            return;

        var calendar = JsonSerializer.Deserialize<CalendarResponse>(cached.ResponseJson);
        if (calendar is null)
            return;

        var updatedDays = calendar.Days.Select(x =>
        {
            if (x.Date != parsedDate)
                return x;

            var colors = x.EatingInColors.ToList();
            if (isEatingIn && !colors.Contains(color))
                colors.Add(color);
            else if (!isEatingIn)
                colors.Remove(color);

            return x with { EatingInColors = colors };
        }).ToList();

        var updatedJson = JsonSerializer.Serialize(calendar with { Days = updatedDays });
        await _cacheStore.PutCalendarAsync(householdId, month, updatedJson, month);
    }

    private async Task<GuestDto?> FindGuestProfileAsync(string householdId, Guid guestId)
    {
        var cachedGuests = await _cacheStore.GetGuestsAsync(householdId);
        if (cachedGuests is not null)
        {
            var guests = JsonSerializer.Deserialize<IReadOnlyList<GuestDto>>(cachedGuests.ResponseJson);
            var match = guests?.FirstOrDefault(x => x.Id == guestId);
            if (match is not null)
                return match;
        }

        // A guest session has no guest list, but knows its own profile.
        if (await GetActiveHousemateIdAsync() != guestId)
            return null;

        var name = await _jsRuntime.InvokeAsync<string?>("localStorage.getItem", "activeHousemateName");
        var color = await _jsRuntime.InvokeAsync<string?>("localStorage.getItem", "activeHousemateColor");
        if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(color))
            return null;

        return new GuestDto(guestId, name, color, false);
    }

    private async Task ApplyDishOptimisticUpdate(string householdId, string date, string description, int? dinnerTimeHour, int? dinnerTimeMinute, IReadOnlyList<Guid>? savedDishIds = null)
    {
        var dayPlan = await GetCachedDayPlanAsync(householdId, date);
        if (dayPlan is null)
            return;

        var housemateId = await GetActiveHousemateIdAsync();

        var updatedDish = dayPlan.Dish is not null
            ? dayPlan.Dish with { Description = description, LastChangedByHousemateId = housemateId ?? dayPlan.Dish.LastChangedByHousemateId, LastChangedAt = DateTimeOffset.UtcNow, DinnerTimeHour = dinnerTimeHour, DinnerTimeMinute = dinnerTimeMinute, SavedDishIds = savedDishIds }
            : new DishDto(description, housemateId, DateTimeOffset.UtcNow, dinnerTimeHour, dinnerTimeMinute, savedDishIds);

        await SaveDayPlanUpdateAsync(householdId, date, dayPlan with { Dish = updatedDish });
    }

    private async Task ApplyDishDeleteOptimisticUpdate(string householdId, string date)
    {
        var dayPlan = await GetCachedDayPlanAsync(householdId, date);
        if (dayPlan is null)
            return;

        await SaveDayPlanUpdateAsync(householdId, date, dayPlan with { Dish = null });
    }

    private async Task ApplyChefOptimisticUpdate(string householdId, string date, Guid housemateId, bool isChef)
    {
        var dayPlan = await GetCachedDayPlanAsync(householdId, date);
        if (dayPlan is null)
            return;

        var updatedAttendance = dayPlan.Attendance
            .Select(x => x.HousemateId == housemateId ? x with { IsChef = isChef } : x)
            .ToList();

        await SaveDayPlanUpdateAsync(householdId, date, dayPlan with { Attendance = updatedAttendance });
    }

    private async Task ApplyCommentOptimisticUpdate(string householdId, string date, Guid housemateId, string text)
    {
        var dayPlan = await GetCachedDayPlanAsync(householdId, date);
        if (dayPlan is null)
            return;

        var existingComment = dayPlan.Comments.FirstOrDefault(x => x.HousemateId == housemateId);
        IReadOnlyList<CommentDto> updatedComments;

        if (existingComment is not null)
        {
            updatedComments = dayPlan.Comments
                .Select(x => x.HousemateId == housemateId ? x with { Text = text } : x)
                .ToList();
        }
        else
        {
            // New comment: look up housemate details from attendance.
            var housemate = dayPlan.Attendance.FirstOrDefault(x => x.HousemateId == housemateId);
            var newComment = new CommentDto(
                housemateId,
                housemate?.HousemateName ?? "",
                housemate?.Color ?? "",
                text,
                DateTimeOffset.UtcNow);
            updatedComments = dayPlan.Comments.Append(newComment).ToList();
        }

        await SaveDayPlanUpdateAsync(householdId, date, dayPlan with { Comments = updatedComments });
    }

    private async Task ApplyCommentDeleteOptimisticUpdate(string householdId, string date, Guid housemateId)
    {
        var dayPlan = await GetCachedDayPlanAsync(householdId, date);
        if (dayPlan is null)
            return;

        var updatedComments = dayPlan.Comments
            .Where(x => x.HousemateId != housemateId)
            .ToList();

        await SaveDayPlanUpdateAsync(householdId, date, dayPlan with { Comments = updatedComments });
    }

    private async Task ClearSessionAndRedirectAsync(string householdId)
    {
        // Clear cache and mutation queue from IndexedDB.
        await _cacheStore.ClearAllAsync(householdId);

        // Save the current page URL so the user is redirected back after re-login.
        await SaveReturnUrlAsync();

        // Clear session from localStorage.
        await _sessionService.ClearSessionTokensAsync();

        // Use a small delay to ensure IndexedDB writes are flushed before the page reload kills pending operations.
        await Task.Delay(100);

        _navigationManager.NavigateTo("/", forceLoad: true);
    }

    private async Task<DayPlanResponse?> GetCachedDayPlanAsync(string householdId, string date)
    {
        var cached = await _cacheStore.GetDayPlanAsync(householdId, date);
        if (cached is null)
            return null;

        return JsonSerializer.Deserialize<DayPlanResponse>(cached.ResponseJson);
    }

    private async Task SaveDayPlanUpdateAsync(string householdId, string date, DayPlanResponse updatedDayPlan)
    {
        var updatedJson = JsonSerializer.Serialize(updatedDayPlan);
        await _cacheStore.PutDayPlanAsync(householdId, date, updatedJson);
    }

    private async Task<Guid?> GetActiveHousemateIdAsync()
    {
        var value = await _jsRuntime.InvokeAsync<string?>("localStorage.getItem", "activeHousemateId");
        return Guid.TryParse(value, out var parsed) ? parsed : null;
    }

    private async Task<bool> IsGuestSessionAsync()
    {
        var role = await _jsRuntime.InvokeAsync<string?>("localStorage.getItem", ActiveHousemateService.RoleStorageKey);
        return role == ActiveHousemateService.GuestRole;
    }

    private async Task<string?> GetHouseholdIdAsync()
    {
        return await _jsRuntime.InvokeAsync<string?>("localStorage.getItem", "householdId");
    }

    private async Task RedirectToLoginAsync()
    {
        await SaveReturnUrlAsync();

        // Clear session tokens so LoginPage does not auto-redirect back (which would create a loop).
        await _sessionService.ClearSessionTokensAsync();

        _navigationManager.NavigateTo("/", forceLoad: true);
    }

    private async Task SaveReturnUrlAsync()
    {
        var currentUri = _navigationManager.ToBaseRelativePath(_navigationManager.Uri);
        if (!string.IsNullOrWhiteSpace(currentUri))
            await _jsRuntime.InvokeVoidAsync("localStorage.setItem", "returnUrl", "/" + currentUri);
    }

    private async Task<Dictionary<string, string>> BuildMutationHeadersAsync()
    {
        var headers = new Dictionary<string, string>();

        var token = await _jsRuntime.InvokeAsync<string?>("localStorage.getItem", "jwt");
        if (!string.IsNullOrWhiteSpace(token))
            headers["Authorization"] = $"Bearer {token}";

        var activeHousemateId = await GetActiveHousemateIdAsync();
        if (activeHousemateId is not null)
            headers["X-Housemate-Id"] = activeHousemateId.Value.ToString();

        return headers;
    }

    private async Task EnqueueMutationAsync(string householdId, string method, string url, string? body, string date, string mutationType)
    {
        var headers = await BuildMutationHeadersAsync();
        var mutation = new QueuedMutation(
            0, householdId, method, url, headers, body,
            DateTimeOffset.UtcNow, DateOnly.ParseExact(date, "yyyy-MM-dd"), mutationType);

        await _mutationQueue.EnqueueAsync(householdId, mutation);
    }
}
