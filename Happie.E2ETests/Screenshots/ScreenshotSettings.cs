using System.Text.RegularExpressions;
using Happie.E2ETests.Infrastructure;

namespace Happie.E2ETests.Screenshots;

/// <summary>
/// The settings of the screenshot capture tool. The tool runs only on request: set the environment variable
/// <see cref="LabelVariable"/> to the label of the set to capture (any name, for example before, after or dark).
/// </summary>
public static partial class ScreenshotSettings
{
    /// <summary>The environment variable that selects the set label and switches the capture tests on.</summary>
    public const string LabelVariable = "HAPPIE_SCREENSHOT_LABEL";

    /// <summary>The environment variable that selects the theme: light, dark or system.</summary>
    public const string ThemeVariable = "HAPPIE_SCREENSHOT_THEME";

    /// <summary>The environment variable that names the feature, which decides the output folder.</summary>
    public const string FeatureVariable = "HAPPIE_SCREENSHOT_FEATURE";

    /// <summary>Comma separated state ids or id prefixes. Required by mode focused. In other modes it is optional and limits the run to the matching states.</summary>
    public const string StatesVariable = "HAPPIE_SCREENSHOT_STATES";

    /// <summary>Optional viewport selection: phone, desktop or both (the default).</summary>
    public const string ViewportsVariable = "HAPPIE_SCREENSHOT_VIEWPORTS";

    /// <summary>The environment variable that selects the capture mode. It has no default, so the user always chooses a mode.</summary>
    public const string ModeVariable = "HAPPIE_SCREENSHOT_MODE";

    /// <summary>The feature that is used when <see cref="FeatureVariable"/> is not set.</summary>
    public const string DefaultFeature = "dark-mode";

    /// <summary>The themes the tool accepts.</summary>
    public static readonly IReadOnlyList<string> Themes = ["light", "dark", "system"];

    /// <summary>Whether the capture tests run. They are skipped unless the label variable is set.</summary>
    public static bool IsEnabled => !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(LabelVariable));

    /// <summary>The label of the set to capture.</summary>
    public static string Label
    {
        get
        {
            var label = Environment.GetEnvironmentVariable(LabelVariable)?.Trim();

            if (label is null || !NamePattern().IsMatch(label))
                throw new InvalidOperationException($"The environment variable {LabelVariable} must contain letters, digits, dots, underscores or dashes only, but it is '{label}'.");

            return label;
        }
    }

    /// <summary>The capture mode. Without <see cref="ModeVariable"/> the tool fails and lists the available modes.</summary>
    public static ScreenshotMode Mode => ScreenshotModes.Find(Environment.GetEnvironmentVariable(ModeVariable));

    /// <summary>The theme of the set. Without <see cref="ThemeVariable"/>, a label named dark is dark and every other label is light.</summary>
    public static string Theme
    {
        get
        {
            var theme = Environment.GetEnvironmentVariable(ThemeVariable)?.Trim().ToLowerInvariant();

            if (string.IsNullOrEmpty(theme))
                return Label.Equals("dark", StringComparison.OrdinalIgnoreCase) ? "dark" : "light";

            if (!Themes.Contains(theme))
                throw new InvalidOperationException($"The environment variable {ThemeVariable} must be one of {string.Join(", ", Themes)}, but it is '{theme}'.");

            return theme;
        }
    }

    /// <summary>The feature name. The sets are written to artifacts/{feature}-screenshots/{label}.</summary>
    public static string Feature
    {
        get
        {
            var feature = Environment.GetEnvironmentVariable(FeatureVariable)?.Trim();

            if (string.IsNullOrEmpty(feature))
                return DefaultFeature;

            if (!NamePattern().IsMatch(feature))
                throw new InvalidOperationException($"The environment variable {FeatureVariable} must contain letters, digits, dots, underscores or dashes only, but it is '{feature}'.");

            return feature;
        }
    }

    /// <summary>Whether the run is limited to some states or one viewport. A limited run keeps the files of the other states and viewports.</summary>
    public static bool IsFiltered => StatePrefixes.Count > 0 || Devices.Count < 2;

    /// <summary>The state ids or id prefixes of <see cref="StatesVariable"/>. Empty when the variable is not set.</summary>
    public static IReadOnlyList<string> StatePrefixes =>
        Environment.GetEnvironmentVariable(StatesVariable)?.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) ?? [];

    /// <summary>The devices to capture, from <see cref="ViewportsVariable"/>: phone, desktop or both (the default).</summary>
    public static IReadOnlyList<DeviceType> Devices
    {
        get
        {
            var viewports = Environment.GetEnvironmentVariable(ViewportsVariable)?.Trim().ToLowerInvariant();

            return viewports switch
            {
                null or "" or "both" => [DeviceType.Phone, DeviceType.Desktop],
                "phone" => [DeviceType.Phone],
                "desktop" => [DeviceType.Desktop],
                _ => throw new InvalidOperationException($"The environment variable {ViewportsVariable} must be phone, desktop or both, but it is '{viewports}'."),
            };
        }
    }

    /// <summary>The folder that receives the PNG files of a set.</summary>
    public static string GetOutputDirectory(string repositoryRoot, string label) =>
        Path.Combine(repositoryRoot, "artifacts", $"{Feature}-screenshots", label);

    [GeneratedRegex("^[A-Za-z0-9._-]+$")]
    private static partial Regex NamePattern();
}
