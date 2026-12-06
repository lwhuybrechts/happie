using Microsoft.JSInterop;

namespace Happie.Web.Services.Caching;

/// <summary>Wraps JS interop calls to window.happieCache for IndexedDB caching.</summary>
public class CacheStore : ICacheStore
{
    private const int MaxDayPlanEntries = 30;
    private const int MaxCalendarEntries = 6;

    private readonly IJSRuntime _jsRuntime;
    private bool _isAvailable;

    public CacheStore(IJSRuntime jsRuntime)
    {
        _jsRuntime = jsRuntime;
    }

    /// <inheritdoc />
    public async Task InitializeAsync()
    {
        try
        {
            await _jsRuntime.InvokeVoidAsync("window.happieCache.initialize");
            _isAvailable = await _jsRuntime.InvokeAsync<bool>("window.happieCache.isAvailable");
        }
        catch (JSException)
        {
            _isAvailable = false;
        }
    }

    /// <inheritdoc />
    public async Task<CachedDayPlan?> GetDayPlanAsync(string householdId, string date)
    {
        if (!_isAvailable)
            return null;

        try
        {
            var entry = await _jsRuntime.InvokeAsync<DayPlanEntry?>("window.happieCache.getDayPlan", householdId, date);
            if (entry is null)
                return null;

            return new CachedDayPlan(entry.Date, entry.ResponseJson, entry.Timestamp);
        }
        catch (JSException)
        {
            return null;
        }
    }

    /// <inheritdoc />
    public async Task PutDayPlanAsync(string householdId, string date, string responseJson)
    {
        if (!_isAvailable)
            return;

        try
        {
            var count = await _jsRuntime.InvokeAsync<int>("window.happieCache.getDayPlanCount", householdId);
            if (count >= MaxDayPlanEntries)
            {
                var oldestKey = await _jsRuntime.InvokeAsync<string?>("window.happieCache.getOldestDayPlanKey", householdId);
                if (oldestKey is not null)
                {
                    // Key format: {householdId}_{date} — extract the date part.
                    var separatorIndex = oldestKey.IndexOf('_');
                    if (separatorIndex >= 0)
                    {
                        var oldestDate = oldestKey[(separatorIndex + 1)..];
                        await _jsRuntime.InvokeVoidAsync("window.happieCache.deleteDayPlan", householdId, oldestDate);
                    }
                }
            }

            var timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            await _jsRuntime.InvokeVoidAsync("window.happieCache.putDayPlan", householdId, date, responseJson, timestamp);
        }
        catch (JSException)
        {
            // IndexedDB operation failed; treat as unavailable gracefully.
        }
    }

    /// <inheritdoc />
    public async Task DeleteDayPlanAsync(string householdId, string date)
    {
        if (!_isAvailable)
            return;

        try
        {
            await _jsRuntime.InvokeVoidAsync("window.happieCache.deleteDayPlan", householdId, date);
        }
        catch (JSException)
        {
            // IndexedDB operation failed; treat as unavailable gracefully.
        }
    }

    /// <inheritdoc />
    public async Task<CachedCalendar?> GetCalendarAsync(string householdId, string month)
    {
        if (!_isAvailable)
            return null;

        try
        {
            var entry = await _jsRuntime.InvokeAsync<CalendarEntry?>("window.happieCache.getCalendar", householdId, month);
            if (entry is null)
                return null;

            return new CachedCalendar(entry.Month, entry.ResponseJson, entry.Timestamp);
        }
        catch (JSException)
        {
            return null;
        }
    }

    /// <inheritdoc />
    public async Task PutCalendarAsync(string householdId, string month, string responseJson, string viewedMonth)
    {
        if (!_isAvailable)
            return;

        try
        {
            var existingKeys = await _jsRuntime.InvokeAsync<string[]>("window.happieCache.getCalendarKeys", householdId);
            var newKey = $"{householdId}_{month}";

            if (existingKeys.Length >= MaxCalendarEntries && !existingKeys.Contains(newKey))
            {
                // Use cluster-based eviction: today cluster (today ± 1) and viewed cluster (viewed ± 1) are protected.
                var todayMonth = DateTime.Now.ToString("yyyy-MM");
                var keyToEvict = await _jsRuntime.InvokeAsync<string?>("window.happieCache.getEvictableCalendarKey", householdId, todayMonth, viewedMonth);

                if (keyToEvict is not null)
                {
                    // Key format: {householdId}_{month} — extract the month part.
                    var separatorIndex = keyToEvict.IndexOf('_');
                    if (separatorIndex >= 0)
                    {
                        var monthToEvict = keyToEvict[(separatorIndex + 1)..];
                        await _jsRuntime.InvokeVoidAsync("window.happieCache.deleteCalendar", householdId, monthToEvict);
                    }
                }
                // If keyToEvict is null, all entries are in protected clusters — allow cache to temporarily exceed limit.
            }

            var timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            await _jsRuntime.InvokeVoidAsync("window.happieCache.putCalendar", householdId, month, responseJson, timestamp);
        }
        catch (JSException)
        {
            // IndexedDB operation failed; treat as unavailable gracefully.
        }
    }

    /// <inheritdoc />
    public async Task DeleteCalendarAsync(string householdId, string month)
    {
        if (!_isAvailable)
            return;

        try
        {
            await _jsRuntime.InvokeVoidAsync("window.happieCache.deleteCalendar", householdId, month);
        }
        catch (JSException)
        {
            // IndexedDB operation failed; treat as unavailable gracefully.
        }
    }

    /// <inheritdoc />
    public async Task<CachedSavedDishes?> GetSavedDishesAsync(string householdId)
    {
        if (!_isAvailable)
            return null;

        try
        {
            var entry = await _jsRuntime.InvokeAsync<SavedDishesEntry?>("window.happieCache.getSavedDishes", householdId);
            if (entry is null)
                return null;

            return new CachedSavedDishes(entry.ResponseJson, entry.Timestamp);
        }
        catch (JSException)
        {
            return null;
        }
    }

    /// <inheritdoc />
    public async Task PutSavedDishesAsync(string householdId, string responseJson)
    {
        if (!_isAvailable)
            return;

        try
        {
            var timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            await _jsRuntime.InvokeVoidAsync("window.happieCache.putSavedDishes", householdId, responseJson, timestamp);
        }
        catch (JSException)
        {
            // IndexedDB operation failed; treat as unavailable gracefully.
        }
    }

    /// <inheritdoc />
    public async Task DeleteSavedDishesAsync(string householdId)
    {
        if (!_isAvailable)
            return;

        try
        {
            await _jsRuntime.InvokeVoidAsync("window.happieCache.deleteSavedDishes", householdId);
        }
        catch (JSException)
        {
            // IndexedDB operation failed; treat as unavailable gracefully.
        }
    }

    /// <inheritdoc />
    public async Task<CachedGuests?> GetGuestsAsync(string householdId)
    {
        if (!_isAvailable)
            return null;

        try
        {
            var entry = await _jsRuntime.InvokeAsync<GuestsEntry?>("window.happieCache.getGuests", householdId);
            if (entry is null)
                return null;

            return new CachedGuests(entry.ResponseJson, entry.Timestamp);
        }
        catch (JSException)
        {
            return null;
        }
    }

    /// <inheritdoc />
    public async Task PutGuestsAsync(string householdId, string responseJson)
    {
        if (!_isAvailable)
            return;

        try
        {
            var timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            await _jsRuntime.InvokeVoidAsync("window.happieCache.putGuests", householdId, responseJson, timestamp);
        }
        catch (JSException)
        {
            // IndexedDB operation failed; treat as unavailable gracefully.
        }
    }

    /// <inheritdoc />
    public async Task DeleteGuestsAsync(string householdId)
    {
        if (!_isAvailable)
            return;

        try
        {
            await _jsRuntime.InvokeVoidAsync("window.happieCache.deleteGuests", householdId);
        }
        catch (JSException)
        {
            // IndexedDB operation failed; treat as unavailable gracefully.
        }
    }

    /// <inheritdoc />
    public async Task ClearAllAsync(string householdId)
    {
        if (!_isAvailable)
            return;

        try
        {
            await _jsRuntime.InvokeVoidAsync("window.happieCache.clearAll", householdId);
        }
        catch (JSException)
        {
            // IndexedDB operation failed; treat as unavailable gracefully.
        }
    }

    /// <summary>Internal DTO for deserializing DayPlan entries from JS interop.</summary>
    private sealed class DayPlanEntry
    {
        public string Date { get; set; } = string.Empty;
        public string ResponseJson { get; set; } = string.Empty;
        public long Timestamp { get; set; }
    }

    /// <summary>Internal DTO for deserializing Calendar entries from JS interop.</summary>
    private sealed class CalendarEntry
    {
        public string Month { get; set; } = string.Empty;
        public string ResponseJson { get; set; } = string.Empty;
        public long Timestamp { get; set; }
    }

    /// <summary>Internal DTO for deserializing guest list entries from JS interop.</summary>
    private sealed class GuestsEntry
    {
        public string ResponseJson { get; set; } = string.Empty;
        public long Timestamp { get; set; }
    }

    /// <summary>Internal DTO for deserializing saved dishes entries from JS interop.</summary>
    private sealed class SavedDishesEntry
    {
        public string ResponseJson { get; set; } = string.Empty;
        public long Timestamp { get; set; }
    }
}
