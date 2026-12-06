namespace Happie.Web.Services.Caching;

/// <summary>Abstracts IndexedDB cache operations for DayPlan and Calendar responses.</summary>
public interface ICacheStore
{
    /// <summary>Initializes the IndexedDB database and checks availability.</summary>
    Task InitializeAsync();

    /// <summary>Gets a cached DayPlan entry, or null if not found or unavailable.</summary>
    Task<CachedDayPlan?> GetDayPlanAsync(string householdId, string date);

    /// <summary>Stores a DayPlan entry, evicting the oldest if the 30-entry limit is reached.</summary>
    Task PutDayPlanAsync(string householdId, string date, string responseJson);

    /// <summary>Deletes a cached DayPlan entry.</summary>
    Task DeleteDayPlanAsync(string householdId, string date);

    /// <summary>Gets a cached Calendar entry, or null if not found or unavailable.</summary>
    Task<CachedCalendar?> GetCalendarAsync(string householdId, string month);

    /// <summary>Stores a Calendar entry, enforcing the 6-entry limit per household with cluster-based protection.</summary>
    Task PutCalendarAsync(string householdId, string month, string responseJson, string viewedMonth);

    /// <summary>Deletes a cached Calendar entry.</summary>
    Task DeleteCalendarAsync(string householdId, string month);

    /// <summary>Gets a cached saved dishes entry, or null if not found or unavailable.</summary>
    Task<CachedSavedDishes?> GetSavedDishesAsync(string householdId);

    /// <summary>Stores a saved dishes entry for the household.</summary>
    Task PutSavedDishesAsync(string householdId, string responseJson);

    /// <summary>Deletes a cached saved dishes entry.</summary>
    Task DeleteSavedDishesAsync(string householdId);

    /// <summary>Gets a cached guest list entry, or null if not found or unavailable.</summary>
    Task<CachedGuests?> GetGuestsAsync(string householdId);

    /// <summary>Stores a guest list entry for the household.</summary>
    Task PutGuestsAsync(string householdId, string responseJson);

    /// <summary>Deletes a cached guest list entry.</summary>
    Task DeleteGuestsAsync(string householdId);

    /// <summary>Clears all cache and mutation queue entries for the given household.</summary>
    Task ClearAllAsync(string householdId);
}
