using Happie.Web.Services.Caching;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace Happie.Web.Services;

/// <summary>Manages session state: provides logout functionality by clearing stored credentials and redirecting to the login page.</summary>
public class SessionService
{
    private readonly IJSRuntime _jsRuntime;
    private readonly NavigationManager _navigationManager;
    private readonly ICacheStore _cacheStore;
    private readonly PushNotificationService? _pushNotificationService;

    // The push notification service is optional so that tests that never touch push can construct the service without it.
    public SessionService(
        IJSRuntime jsRuntime,
        NavigationManager navigationManager,
        ICacheStore cacheStore,
        PushNotificationService? pushNotificationService = null)
    {
        _jsRuntime = jsRuntime;
        _navigationManager = navigationManager;
        _cacheStore = cacheStore;
        _pushNotificationService = pushNotificationService;
    }

    /// <summary>
    /// Removes the push subscription of the ending session and all session-related tokens from localStorage,
    /// without navigating or clearing the cache.
    /// </summary>
    public async Task ClearSessionTokensAsync()
    {
        // The push subscription is removed first, because the backend call needs the JWT that is cleared below.
        if (_pushNotificationService is not null)
            await _pushNotificationService.UnsubscribeAsync();

        await _jsRuntime.InvokeVoidAsync("localStorage.removeItem", "jwt");
        await _jsRuntime.InvokeVoidAsync("localStorage.removeItem", "activeHousemateId");
        await _jsRuntime.InvokeVoidAsync("localStorage.removeItem", "activeHousemateName");
        await _jsRuntime.InvokeVoidAsync("localStorage.removeItem", "activeHousemateColor");
        await _jsRuntime.InvokeVoidAsync("localStorage.removeItem", ActiveHousemateService.RoleStorageKey);
        await _jsRuntime.InvokeVoidAsync("localStorage.removeItem", "householdId");
    }

    /// <summary>Clears the JWT and active housemate data from localStorage and navigates to the login page.</summary>
    public async Task LogoutAsync()
    {
        // Read householdId before clearing localStorage so we can clear the cache.
        var householdId = await _jsRuntime.InvokeAsync<string?>("localStorage.getItem", "householdId");

        if (!string.IsNullOrEmpty(householdId))
            await _cacheStore.ClearAllAsync(householdId);

        await ClearSessionTokensAsync();

        _navigationManager.NavigateTo("/");
    }
}
