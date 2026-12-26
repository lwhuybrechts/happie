using System.Globalization;
using System.Text.RegularExpressions;

namespace Happie.Web.Tests.Theme;

// Feature: dark-mode, Requirement 5.6: Dark text stays readable on Dark surfaces.
public class DarkThemeContrastTests
{
    private const double TextMinimumRatio = 4.5;

    // Dark text tokens that are used on the Dark page and card backgrounds.
    private static readonly string[] TextTokens =
    {
        "--color-text", "--color-text-strong", "--color-text-black", "--color-text-near-black",
        "--color-text-heading", "--color-text-body", "--color-text-secondary", "--color-text-soft",
        "--color-text-muted", "--color-text-muted-cool", "--color-text-muted-slate", "--color-text-dim",
        "--color-text-faint", "--color-text-neutral", "--color-text-subtle", "--color-text-subtle-slate",
        "--color-text-placeholder", "--color-text-section-label", "--color-text-blue-grey",
    };

    // Dark backgrounds that the text tokens above are drawn on.
    private static readonly string[] BackgroundTokens =
    {
        "--color-bg", "--color-surface", "--color-surface-muted", "--color-surface-subtle",
        "--color-surface-alt", "--color-surface-cool",
    };

    // Explicit list of other tested pairs (foreground, background). White-on-fill pairs such as
    // --color-text-on-accent on --color-primary or --color-danger are deliberately not listed: they are known to
    // stay below 4.5:1 and keep the Light look.
    private static readonly (string Foreground, string Background)[] SemanticPairs =
    {
        ("--color-primary-text", "--color-surface"),
        ("--color-primary-text", "--color-primary-tint"),
        ("--color-danger-text", "--color-surface"),
        ("--color-danger-deep", "--color-danger-bg"),
        ("--color-danger-darker", "--color-danger-bg-alt"),
        ("--color-validation-error", "--color-surface"),
        ("--color-warning-text", "--color-surface"),
        ("--color-warning-orange", "--color-warning-bg"),
        ("--color-warning-banner-text", "--color-warning-banner-bg"),
        ("--color-info-text", "--color-info-bg"),
        ("--color-blue-accent", "--color-surface"),
        ("--color-blue-link", "--color-surface"),
        ("--color-accent", "--color-accent-bg"),
        ("--color-pink", "--color-surface"),
        ("--color-text-heading", "--color-nav-bg"),
    };

    private static readonly Regex DarkBlock = new(
        @":root\[data-theme=""dark""\]\s*\{(?<body>.*?)\r?\n\}",
        RegexOptions.Singleline | RegexOptions.Compiled);

    private static readonly Regex TokenDeclaration = new(
        @"(?<name>--[a-z0-9-]+)\s*:\s*(?<value>[^;]+);",
        RegexOptions.Compiled);

    [Fact]
    public void ContrastRatio_DarkTextTokens_MeetMinimumOnBackgrounds()
    {
        // Arrange.
        var tokens = ReadDarkTokens();
        var pairs = TextTokens
            .SelectMany(x => BackgroundTokens.Select(y => (Foreground: x, Background: y)))
            .Concat(SemanticPairs)
            .ToList();

        // Act.
        var failures = pairs
            .Select(x => (x.Foreground, x.Background, Ratio: ContrastRatio(tokens, x.Foreground, x.Background)))
            .Where(x => x.Ratio < TextMinimumRatio)
            .Select(x => $"{x.Foreground} on {x.Background}: {x.Ratio:0.00}:1")
            .ToList();

        // Assert.
        Assert.True(
            failures.Count == 0,
            $"Dark text pairs below {TextMinimumRatio}:1:" + Environment.NewLine + string.Join(Environment.NewLine, failures));
    }

    [Fact]
    public void ContrastRatio_BlackOnWhite_IsTwentyOne()
    {
        // Arrange.
        var black = (0.0, 0.0, 0.0);
        var white = (255.0, 255.0, 255.0);

        // Act.
        var ratio = ContrastRatio(black, white);

        // Assert.
        Assert.Equal(21.0, ratio, 3);
    }

    private static double ContrastRatio(Dictionary<string, string> tokens, string foreground, string background)
    {
        var backgroundColor = ParseColor(tokens[background], null);
        var foregroundColor = ParseColor(tokens[foreground], backgroundColor);
        return ContrastRatio(foregroundColor.Color, backgroundColor.Color);
    }

    private static double ContrastRatio((double R, double G, double B) first, (double R, double G, double B) second)
    {
        var firstLuminance = Luminance(first);
        var secondLuminance = Luminance(second);
        var lighter = Math.Max(firstLuminance, secondLuminance);
        var darker = Math.Min(firstLuminance, secondLuminance);
        return (lighter + 0.05) / (darker + 0.05);
    }

    private static double Luminance((double R, double G, double B) color)
    {
        static double Channel(double value)
        {
            var scaled = value / 255.0;
            return scaled <= 0.03928 ? scaled / 12.92 : Math.Pow((scaled + 0.055) / 1.055, 2.4);
        }

        return 0.2126 * Channel(color.R) + 0.7152 * Channel(color.G) + 0.0722 * Channel(color.B);
    }

    // Parses #rrggbb, #rgb, rgb(a)(...) and 'transparent'. Alpha colors are blended over the given backdrop.
    private static ((double R, double G, double B) Color, double Alpha) ParseColor(
        string value,
        ((double R, double G, double B) Color, double Alpha)? backdrop)
    {
        var text = value.Trim().ToLowerInvariant();
        if (text == "transparent")
            return ((0, 0, 0), 0);

        if (text.StartsWith('#'))
        {
            var hex = text[1..];
            if (hex.Length == 3)
                hex = string.Concat(hex.Select(x => new string(x, 2)));

            return ((
                int.Parse(hex[..2], NumberStyles.HexNumber),
                int.Parse(hex.Substring(2, 2), NumberStyles.HexNumber),
                int.Parse(hex.Substring(4, 2), NumberStyles.HexNumber)), 1);
        }

        var parts = text[(text.IndexOf('(') + 1)..text.IndexOf(')')]
            .Split(',', StringSplitOptions.TrimEntries)
            .Select(x => double.Parse(x, CultureInfo.InvariantCulture))
            .ToArray();
        var alpha = parts.Length > 3 ? parts[3] : 1;
        if (backdrop is null || alpha >= 1)
            return ((parts[0], parts[1], parts[2]), alpha);

        var under = backdrop.Value.Color;
        return ((
            parts[0] * alpha + under.R * (1 - alpha),
            parts[1] * alpha + under.G * (1 - alpha),
            parts[2] * alpha + under.B * (1 - alpha)), alpha);
    }

    private static Dictionary<string, string> ReadDarkTokens()
    {
        var path = Path.Combine(FindRepositoryRoot(), "Happie.Web", "wwwroot", "css", "theme.css");
        var block = DarkBlock.Match(File.ReadAllText(path));
        if (!block.Success)
            throw new InvalidOperationException("Dark token block not found in theme.css.");

        return TokenDeclaration.Matches(block.Groups["body"].Value)
            .ToDictionary(x => x.Groups["name"].Value, x => x.Groups["value"].Value.Trim());
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Happie.Web", "Happie.Web.csproj")))
                return directory.FullName;

            directory = directory.Parent;
        }

        throw new InvalidOperationException("Repository root with Happie.Web/Happie.Web.csproj not found.");
    }
}
