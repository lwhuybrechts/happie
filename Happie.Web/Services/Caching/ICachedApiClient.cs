using Happie.Shared.Contracts;
using Happie.Shared.Domain;

namespace Happie.Web.Services.Caching;

/// <summary>Central API facade providing stale-while-revalidate caching for reads and offline queueing for writes.</summary>
public interface ICachedApiClient
{
    /// <summary>Raised when a background refresh returns a new DayPlanResponse that differs from the cached version.</summary>
    event Action<DayPlanResponse>? OnDayPlanUpdated;

    /// <summary>Raised when a background refresh returns a new CalendarResponse that differs from the cached version.</summary>
    event Action<DateOnly, CalendarResponse>? OnCalendarUpdated;

    /// <summary>Raised when a background refresh returns a new saved dishes list that differs from the cached version.</summary>
    event Action<IReadOnlyList<SavedDishDto>>? OnSavedDishesUpdated;

    /// <summary>Raised when a background refresh returns a new guest list that differs from the cached version.</summary>
    event Action<IReadOnlyList<GuestDto>>? OnGuestsUpdated;

    /// <summary>Whether the last fetch was a cold cache fetch (no cached data available).</summary>
    bool IsColdCacheFetch { get; }

    /// <summary>Whether the last fetch resulted in a load error.</summary>
    bool HasLoadError { get; }

    /// <summary>Gets the day plan for the given date using stale-while-revalidate. Returns a result record with cached data and an optional background refresh task.</summary>
    Task<DayPlanFetchResult> GetDayPlanAsync(string date);

    /// <summary>Gets the calendar for the given month using stale-while-revalidate. Returns a result record with cached data and an optional background refresh task.</summary>
    Task<CalendarFetchResult> GetCalendarAsync(DateOnly viewedMonth);

    /// <summary>Saves an attendance change. Online: sends HTTP and updates cache. Offline: queues mutation and applies optimistically.</summary>
    Task<bool> SaveAttendanceAsync(string date, Guid housemateId, AttendanceStatus status);

    /// <summary>Saves a dish change. Online: sends HTTP and updates cache. Offline: queues mutation and applies optimistically.</summary>
    Task<bool> SaveDishAsync(string date, string? description, int? dinnerTimeHour, int? dinnerTimeMinute, int timezoneOffsetMinutes, IReadOnlyList<Guid>? savedDishIds = null, string? resolvedDescription = null);

    /// <summary>Deletes the dish for a given date. Online: sends HTTP and updates cache. Offline: queues mutation and applies optimistically.</summary>
    Task<bool> DeleteDishAsync(string date);

    /// <summary>Saves a chef status change. Online: sends HTTP and updates cache. Offline: queues mutation and applies optimistically.</summary>
    Task<bool> SaveChefStatusAsync(string date, Guid housemateId, bool isChef);

    /// <summary>Saves a comment. Online: sends HTTP and updates cache. Offline: queues mutation and applies optimistically.</summary>
    Task<bool> SaveCommentAsync(string date, Guid housemateId, string text);

    /// <summary>Deletes a comment. Online: sends HTTP and updates cache. Offline: queues mutation and applies optimistically.</summary>
    Task<bool> DeleteCommentAsync(string date, Guid housemateId);

    /// <summary>Gets the saved dishes list using stale-while-revalidate. Returns cached data immediately if available.</summary>
    Task<SavedDishesFetchResult> GetSavedDishesAsync();

    /// <summary>Refetches the saved dishes list from the API and replaces the cache entry. Called after successful mutations. If the refetch fails, deletes the cache entry so the next access triggers a fresh fetch.</summary>
    Task RefreshSavedDishesCacheAsync();

    /// <summary>Gets the household's guest list using stale-while-revalidate. Returns cached data immediately if available.</summary>
    Task<GuestsFetchResult> GetGuestsAsync();

    /// <summary>Refetches the guest list from the API and replaces the cache entry. Called after every guest mutation. If the refetch fails, deletes the cache entry so the next access triggers a fresh fetch.</summary>
    Task RefreshGuestsCacheAsync();

    /// <summary>Creates a guest. Requires connectivity. Refreshes the guest list cache on success.</summary>
    Task<GuestMutationResult> CreateGuestAsync(string name, string? password);

    /// <summary>Renames a guest and/or changes the guest's color. Requires connectivity. Refreshes the guest list cache on success.</summary>
    Task<GuestMutationResult> UpdateGuestAsync(Guid guestId, string? name, string? color);

    /// <summary>Changes the password of a guest. Requires connectivity. Refreshes the guest list cache on success.</summary>
    Task<GuestMutationResult> UpdateGuestPasswordAsync(Guid guestId, string password);

    /// <summary>Reorders the guests. Requires connectivity. Refreshes the guest list cache on success.</summary>
    Task<bool> ReorderGuestsAsync(IReadOnlyList<Guid> orderedIds);

    /// <summary>Deletes a guest. Requires connectivity. Refreshes the guest list cache on success.</summary>
    Task<bool> DeleteGuestAsync(Guid guestId);

    /// <summary>Adds a guest to a day. Online it refreshes the cached day plan on success; offline it queues the mutation with an optimistic cache update.</summary>
    Task<bool> AddGuestToDayAsync(string date, Guid guestId);

    /// <summary>Removes a guest from a day. Online it refreshes the cached day plan on success; offline it queues the mutation with an optimistic cache update.</summary>
    Task<bool> RemoveGuestFromDayAsync(string date, Guid guestId);

    /// <summary>Saves a guest's chef status for a day. Online it refreshes the cached day plan on success; offline it queues the mutation with an optimistic cache update.</summary>
    Task<bool> SaveGuestChefStatusAsync(string date, Guid guestId, bool isChef);

    /// <summary>Saves the status (eating in or unknown) of a guest that attends a day. Online it refreshes the cached day plan on success; offline it queues the mutation with an optimistic cache update.</summary>
    Task<bool> SaveGuestStatusAsync(string date, Guid guestId, AttendanceStatus status);

    /// <summary>Retries the last failed cold cache fetch.</summary>
    Task<DayPlanResponse?> RetryDayPlanAsync(string date);

    /// <summary>Retries the last failed cold cache calendar fetch.</summary>
    Task<CalendarResponse?> RetryCalendarAsync(DateOnly viewedMonth);
}
