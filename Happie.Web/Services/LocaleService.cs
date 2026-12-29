using Happie.Shared.Domain;
using Microsoft.JSInterop;

namespace Happie.Web.Services;

/// <summary>Manages the active locale, persists it to localStorage, and notifies subscribers when it changes.</summary>
public class LocaleService
{
    private const string LocaleStorageKey = "locale";

    private const string ReopenSettingsStorageKey = "reopenSettingsAfterLocaleSwitch";

    private readonly IJSRuntime _jsRuntime;

    /// <summary>Raised whenever the active locale changes.</summary>
    public event Action? LocaleChanged;

    /// <summary>The currently active locale.</summary>
    public Locale CurrentLocale { get; private set; } = LocaleExtensions.Default;

    public LocaleService(IJSRuntime jsRuntime)
    {
        _jsRuntime = jsRuntime;
    }

    /// <summary>Reads the persisted locale from localStorage and sets CurrentLocale. On first visit, detects the browser language.</summary>
    public async Task InitializeAsync()
    {
        var storedCode = await _jsRuntime.InvokeAsync<string?>("localStorage.getItem", LocaleStorageKey);

        if (!string.IsNullOrWhiteSpace(storedCode))
        {
            CurrentLocale = storedCode.ToLocale();
            return;
        }

        // First visit — detect browser language.
        var browserLanguage = await _jsRuntime.InvokeAsync<string?>("eval", "navigator.language || navigator.userLanguage");
        CurrentLocale = browserLanguage?.StartsWith("en", StringComparison.OrdinalIgnoreCase) == true
            ? Locale.En
            : LocaleExtensions.Default;
    }

    /// <summary>Marks that the settings dialog must open again after the page reload that applies a new locale.</summary>
    public async Task MarkSettingsReopenAsync()
    {
        await _jsRuntime.InvokeVoidAsync("sessionStorage.setItem", ReopenSettingsStorageKey, "true");
    }

    /// <summary>Returns whether the settings dialog must reopen after a locale switch, and clears that mark.</summary>
    public async Task<bool> ConsumeSettingsReopenAsync()
    {
        var value = await _jsRuntime.InvokeAsync<string?>("sessionStorage.getItem", ReopenSettingsStorageKey);

        if (value is null)
            return false;

        await _jsRuntime.InvokeVoidAsync("sessionStorage.removeItem", ReopenSettingsStorageKey);
        return true;
    }

    /// <summary>Persists the new locale to localStorage, updates CurrentLocale, and raises LocaleChanged.</summary>
    public async Task SetLocaleAsync(Locale locale)
    {
        await _jsRuntime.InvokeVoidAsync("localStorage.setItem", LocaleStorageKey, locale.ToCultureCode());
        CurrentLocale = locale;
        LocaleChanged?.Invoke();
    }
}
