using System.Net.Http.Json;
using Happie.Shared.Contracts;
using Happie.Shared.Domain;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;

namespace Happie.Web.Services;

/// <summary>Handles push notification permission requests and subscription registration with the backend.</summary>
public class PushNotificationService
{
    private readonly IJSRuntime _jsRuntime;
    private readonly HttpClient _httpClient;
    private readonly LocaleService _localeService;
    private readonly IConfiguration _configuration;
    private readonly ILogger<PushNotificationService> _logger;

    private bool _hasCheckedThisSession;

    public PushNotificationService(
        IJSRuntime jsRuntime,
        HttpClient httpClient,
        LocaleService localeService,
        IConfiguration configuration,
        ILogger<PushNotificationService> logger)
    {
        _jsRuntime = jsRuntime;
        _httpClient = httpClient;
        _localeService = localeService;
        _configuration = configuration;
        _logger = logger;
    }

    /// <summary>Whether the user denied push notification permission.</summary>
    public bool PermissionDenied { get; private set; }

    /// <summary>Whether the user has not yet been asked (permission is "default") and should see the enable prompt.</summary>
    public bool ShouldShowEnablePrompt { get; private set; }

    /// <summary>Raised when the permission state changes so UI components can react.</summary>
    public event Action? OnPermissionStateChanged;

    /// <summary>
    /// Checks the current push permission state without triggering the browser prompt.
    /// If already granted, subscribes silently. If denied, sets PermissionDenied.
    /// If "default", sets ShouldShowEnablePrompt so the UI can show an enable button.
    /// Safe to call on page load (no user gesture required).
    /// </summary>
    public async Task CheckPermissionStateAsync()
    {
        if (_hasCheckedThisSession)
            return;

        _hasCheckedThisSession = true;

        try
        {
            var currentState = await _jsRuntime.InvokeAsync<string>("happie.getPushPermissionState");

            if (currentState == "granted")
            {
                // A person who turned push off on this device must not be subscribed silently.
                if (!await IsOptedOutAsync())
                    await SubscribeAndRegisterAsync();

                return;
            }

            if (currentState == "denied")
            {
                PermissionDenied = true;
                OnPermissionStateChanged?.Invoke();
                return;
            }

            if (currentState == "unsupported")
                return;

            // Permission is "default" — show the enable prompt (don't auto-request).
            ShouldShowEnablePrompt = true;
            OnPermissionStateChanged?.Invoke();
        }
        catch (Exception exception)
        {
            _logger.LogWarning(exception, "Failed to check push notification permission state.");
        }
    }

    /// <summary>
    /// Requests push notification permission from the user. MUST be called from a user gesture
    /// (button click) on iOS — calling without a gesture will silently fail.
    /// On grant, subscribes and registers with the backend.
    /// </summary>
    public async Task RequestPermissionAsync()
    {
        try
        {
            var result = await _jsRuntime.InvokeAsync<string>("happie.requestPushPermission");

            ShouldShowEnablePrompt = false;

            if (result == "granted")
            {
                PermissionDenied = false;
                await SubscribeAndRegisterAsync();
            }
            else
            {
                PermissionDenied = result == "denied";
            }

            OnPermissionStateChanged?.Invoke();
        }
        catch (Exception exception)
        {
            _logger.LogWarning(exception, "Failed to request push notification permission.");
        }
    }

    /// <summary>
    /// Re-registers the push subscription with the backend. Call this when the active housemate
    /// changes so the subscription is stored under the correct housemate ID.
    /// </summary>
    public async Task ReRegisterSubscriptionAsync()
    {
        try
        {
            var currentState = await _jsRuntime.InvokeAsync<string>("happie.getPushPermissionState");

            if (currentState != "granted")
                return;

            if (await IsOptedOutAsync())
            {
                // Remove the browser subscription so this device stops delivering to the previous person.
                await UnsubscribeAsync();
                return;
            }

            await SubscribeAndRegisterAsync();
        }
        catch (Exception exception)
        {
            _logger.LogWarning(exception, "Failed to re-register push subscription after housemate change.");
        }
    }

    /// <summary>Determines the push status of this device for the active person. Never throws.</summary>
    public async Task<PushStatus> GetStatusAsync()
    {
        try
        {
            var permissionState = await _jsRuntime.InvokeAsync<string>("happie.getPushPermissionState");

            if (permissionState == "unsupported")
                return PushStatus.Unsupported;

            if (permissionState == "denied")
                return PushStatus.Denied;

            if (permissionState != "granted")
                return PushStatus.NotEnabled;

            if (await IsOptedOutAsync())
                return PushStatus.NotEnabled;

            var endpoint = await _jsRuntime.InvokeAsync<string?>("happie.getPushEndpoint");

            return string.IsNullOrWhiteSpace(endpoint) ? PushStatus.NotEnabled : PushStatus.Enabled;
        }
        catch (Exception exception)
        {
            _logger.LogWarning(exception, "Failed to determine the push status.");
            return PushStatus.NotEnabled;
        }
    }

    /// <summary>
    /// Enables push on this device for the active person: clears the opt-out flag, asks for permission when needed,
    /// subscribes and registers with the backend. MUST be called from a user gesture (button click).
    /// Returns the resulting status. <see cref="PushStatus.NotEnabled"/> means the registration failed.
    /// </summary>
    public async Task<PushStatus> EnableAsync()
    {
        try
        {
            await SetOptOutAsync(false);

            var permissionState = await _jsRuntime.InvokeAsync<string>("happie.getPushPermissionState");

            if (permissionState == "unsupported")
                return PushStatus.Unsupported;

            if (permissionState == "denied")
                return PushStatus.Denied;

            if (permissionState != "granted")
            {
                var result = await _jsRuntime.InvokeAsync<string>("happie.requestPushPermission");

                ShouldShowEnablePrompt = false;

                if (result != "granted")
                {
                    PermissionDenied = result == "denied";
                    OnPermissionStateChanged?.Invoke();
                    return PermissionDenied ? PushStatus.Denied : PushStatus.NotEnabled;
                }
            }

            ShouldShowEnablePrompt = false;
            PermissionDenied = false;

            var isRegistered = await SubscribeAndRegisterAsync();
            OnPermissionStateChanged?.Invoke();

            return isRegistered ? PushStatus.Enabled : PushStatus.NotEnabled;
        }
        catch (Exception exception)
        {
            _logger.LogWarning(exception, "Failed to enable push notifications.");
            return PushStatus.NotEnabled;
        }
    }

    /// <summary>
    /// Turns push off on this device for the active person: sets the opt-out flag first, so the app does not
    /// subscribe again on the next start, then removes the subscription. Never throws.
    /// </summary>
    public async Task DisableAsync()
    {
        try
        {
            await SetOptOutAsync(true);
        }
        catch (Exception exception)
        {
            _logger.LogWarning(exception, "Failed to store the push opt-out flag.");
        }

        await UnsubscribeAsync();
        OnPermissionStateChanged?.Invoke();
    }

    /// <summary>
    /// Removes the push subscription of the session that ends: unsubscribes the browser, clears the
    /// credentials stored for the Service Worker and asks the backend to delete the subscription record.
    /// Call this before the session tokens are removed, because the backend call needs the JWT.
    /// Never throws, so signing out always completes.
    /// </summary>
    public async Task UnsubscribeAsync()
    {
        try
        {
            // Unsubscribing the browser first guarantees that no push reaches this device, even when the backend call fails.
            var endpoint = await _jsRuntime.InvokeAsync<string?>("happie.unsubscribePush");

            // Allow the next session on this device to subscribe again.
            _hasCheckedThisSession = false;
            ShouldShowEnablePrompt = false;

            if (string.IsNullOrWhiteSpace(endpoint))
                return;

            var response = await _httpClient.PostAsJsonAsync("push/unsubscribe", new PushUnsubscribeRequest(endpoint));
            response.EnsureSuccessStatusCode();
        }
        catch (Exception exception)
        {
            _logger.LogWarning(exception, "Failed to remove the push subscription.");
        }
    }

    // Returns the localStorage key of the opt-out flag of the active person, or null without an active person.
    private async Task<string?> GetOptOutKeyAsync()
    {
        var personId = await _jsRuntime.InvokeAsync<string?>("localStorage.getItem", "activeHousemateId");

        return string.IsNullOrWhiteSpace(personId) ? null : $"pushOptOut:{personId}";
    }

    private async Task<bool> IsOptedOutAsync()
    {
        var key = await GetOptOutKeyAsync();

        if (key is null)
            return false;

        return await _jsRuntime.InvokeAsync<string?>("localStorage.getItem", key) == "true";
    }

    private async Task SetOptOutAsync(bool isOptedOut)
    {
        var key = await GetOptOutKeyAsync();

        if (key is null)
            return;

        if (isOptedOut)
            await _jsRuntime.InvokeVoidAsync("localStorage.setItem", key, "true");
        else
            await _jsRuntime.InvokeVoidAsync("localStorage.removeItem", key);
    }

    // Returns whether the subscription was registered with the backend.
    private async Task<bool> SubscribeAndRegisterAsync()
    {
        var vapidPublicKey = _configuration["VapidPublicKey"];

        if (string.IsNullOrWhiteSpace(vapidPublicKey))
        {
            _logger.LogWarning("VapidPublicKey is not configured. Push subscription skipped.");
            return false;
        }

        var subscription = await _jsRuntime.InvokeAsync<PushSubscriptionResult?>("happie.subscribePush", vapidPublicKey);

        if (subscription is null)
        {
            _logger.LogWarning("Push subscription returned null from the browser.");
            return false;
        }

        var request = new PushSubscribeRequest(
            subscription.Endpoint,
            subscription.P256dh,
            subscription.Auth,
            _localeService.CurrentLocale);

        try
        {
            var response = await _httpClient.PostAsJsonAsync("push/subscribe", request);
            response.EnsureSuccessStatusCode();

            // Store credentials in IndexedDB so the Service Worker can renew the subscription.
            await StorePushCredentialsForServiceWorkerAsync(vapidPublicKey);

            return true;
        }
        catch (Exception exception)
        {
            _logger.LogWarning(exception, "Failed to register push subscription with the backend.");
            return false;
        }
    }

    private async Task StorePushCredentialsForServiceWorkerAsync(string vapidPublicKey)
    {
        try
        {
            var jwt = await _jsRuntime.InvokeAsync<string?>("localStorage.getItem", "jwt");
            var housemateId = await _jsRuntime.InvokeAsync<string?>("localStorage.getItem", "activeHousemateId");

            if (string.IsNullOrWhiteSpace(jwt) || string.IsNullOrWhiteSpace(housemateId))
                return;

            await _jsRuntime.InvokeVoidAsync("happie.storePushCredentials", vapidPublicKey, jwt, housemateId);
        }
        catch (Exception exception)
        {
            _logger.LogWarning(exception, "Failed to store push credentials for Service Worker renewal.");
        }
    }

    /// <summary>Represents the push subscription data returned from the JS interop call.</summary>
    private record PushSubscriptionResult(string Endpoint, string P256dh, string Auth);
}
