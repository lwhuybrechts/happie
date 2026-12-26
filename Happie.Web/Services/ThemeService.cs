using Happie.Web.Theme;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;

namespace Happie.Web.Services;

/// <summary>Manages the theme preference, persists it to localStorage, applies it through JavaScript, and notifies subscribers when it changes.</summary>
public class ThemeService
{
    private const string ThemeStorageKey = "theme";

    private readonly IJSRuntime _jsRuntime;
    private readonly ILogger<ThemeService> _logger;

    /// <summary>Raised whenever the theme preference changes.</summary>
    public event Action? PreferenceChanged;

    /// <summary>The currently selected theme preference.</summary>
    public ThemePreference CurrentPreference { get; private set; } = ThemePreference.System;

    public ThemeService(IJSRuntime jsRuntime, ILogger<ThemeService> logger)
    {
        _jsRuntime = jsRuntime;
        _logger = logger;
    }

    /// <summary>Reads the persisted preference from localStorage. Falls back to System when reading fails or the value is unknown. Does not re-apply the theme, because the head script already did.</summary>
    public async Task InitializeAsync()
    {
        try
        {
            var storedValue = await _jsRuntime.InvokeAsync<string?>("localStorage.getItem", ThemeStorageKey);
            CurrentPreference = ThemeResolver.Parse(storedValue);
        }
        catch (Exception exception)
        {
            _logger.LogWarning(exception, "Could not read the theme preference from localStorage. Using System.");
            CurrentPreference = ThemePreference.System;
        }
    }

    /// <summary>Updates CurrentPreference, applies the theme, persists the preference, and raises PreferenceChanged. A failed write is logged and does not undo the applied theme.</summary>
    public async Task SetPreferenceAsync(ThemePreference preference)
    {
        var storageValue = ThemeResolver.ToStorageValue(preference);
        CurrentPreference = preference;

        await _jsRuntime.InvokeVoidAsync("happie.theme.apply", storageValue);

        try
        {
            await _jsRuntime.InvokeVoidAsync("localStorage.setItem", ThemeStorageKey, storageValue);
        }
        catch (Exception exception)
        {
            _logger.LogWarning(exception, "Could not save the theme preference to localStorage. The theme applies for this session only.");
        }

        PreferenceChanged?.Invoke();
    }
}
