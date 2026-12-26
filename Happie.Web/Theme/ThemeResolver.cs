namespace Happie.Web.Theme;

/// <summary>Pure functions that resolve and convert theme preferences.</summary>
public static class ThemeResolver
{
    private const string SystemValue = "system";

    private const string LightValue = "light";

    private const string DarkValue = "dark";

    /// <summary>Maps a preference and the device scheme to the theme to render.</summary>
    public static EffectiveTheme Resolve(ThemePreference preference, EffectiveTheme deviceScheme)
    {
        return preference switch
        {
            ThemePreference.System => deviceScheme,
            ThemePreference.Light => EffectiveTheme.Light,
            ThemePreference.Dark => EffectiveTheme.Dark,
            _ => throw new InvalidOperationException($"Unhandled theme preference '{preference}'.")
        };
    }

    /// <summary>Parses a stored value. Null, empty, or unknown values yield System.</summary>
    public static ThemePreference Parse(string? storedValue)
    {
        return storedValue switch
        {
            LightValue => ThemePreference.Light,
            DarkValue => ThemePreference.Dark,
            _ => ThemePreference.System
        };
    }

    /// <summary>Returns the localStorage value: "system", "light", or "dark".</summary>
    public static string ToStorageValue(ThemePreference preference)
    {
        return preference switch
        {
            ThemePreference.System => SystemValue,
            ThemePreference.Light => LightValue,
            ThemePreference.Dark => DarkValue,
            _ => throw new InvalidOperationException($"Unhandled theme preference '{preference}'.")
        };
    }
}
