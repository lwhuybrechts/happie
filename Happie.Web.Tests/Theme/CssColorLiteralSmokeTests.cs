using System.Text.RegularExpressions;

namespace Happie.Web.Tests.Theme;

// Feature: dark-mode, Requirement 5.5: color values live in theme.css as design tokens.
public class CssColorLiteralSmokeTests
{
    private static readonly string[] NamedColors =
    {
        "white", "black", "red", "green", "blue", "yellow", "orange", "purple", "pink", "brown",
        "gray", "grey", "silver", "gold", "navy", "teal", "maroon", "olive", "lime", "aqua",
        "cyan", "magenta", "fuchsia", "indigo", "violet", "crimson", "coral", "salmon", "tomato",
        "khaki", "beige", "ivory", "lavender", "turquoise", "tan", "plum", "orchid", "azure",
        "whitesmoke", "lightgray", "lightgrey", "darkgray", "darkgrey", "dimgray", "dimgrey",
        "gainsboro", "snow", "slategray", "slategrey", "lightblue", "darkblue", "lightgreen",
        "darkgreen", "darkred", "skyblue", "steelblue", "royalblue", "firebrick", "goldenrod",
    };

    // Entries are (path relative to Happie.Web, lowercase literal, reason).
    private static readonly (string File, string Literal, string Reason)[] Allowlist =
    {
        // The base64 data-URI SVG in .blazor-error-boundary contains no scannable literal, so no entry is needed.
    };

    private static readonly string[] ExcludedDirectories =
    {
        "/wwwroot/css/theme.css",
        "/wwwroot/lib/",
        "/bin/",
        "/obj/",
    };

    private static readonly Regex BlockComment = new(@"/\*.*?\*/", RegexOptions.Singleline | RegexOptions.Compiled);

    private static readonly Regex Declaration = new(@"(?<property>[a-zA-Z-]+)\s*:\s*(?<value>[^;{}]+)", RegexOptions.Compiled);

    private static readonly Regex HexLiteral = new(@"(?<![\w&])(?:#|%23)[0-9a-fA-F]{3,8}(?![\w-])", RegexOptions.Compiled);

    private static readonly Regex ColorFunction = new(@"\b(?:rgb|rgba|hsl|hsla|hwb|lab|lch|oklab|oklch|color)\(", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex UrlFunction = new(@"url\([^)]*\)", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex NamedColor = new(
        @"(?<![\w#%-])(?:" + string.Join("|", NamedColors) + @")(?![\w-])",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    [Fact]
    public void ScanCssFiles_OutsideThemeCss_ContainsNoColorLiterals()
    {
        // Arrange.
        var webRoot = Path.Combine(FindRepositoryRoot(), "Happie.Web");
        var files = Directory.EnumerateFiles(webRoot, "*.css", SearchOption.AllDirectories)
            .Where(x => !IsExcluded(x))
            .ToList();

        // Act.
        var violations = files
            .SelectMany(x => FindColorLiterals(x, webRoot))
            .Where(x => !IsAllowlisted(x.File, x.Literal))
            .Select(x => $"{x.File}: {x.Literal} in '{x.Declaration}'")
            .ToList();

        // Assert.
        Assert.True(
            violations.Count == 0,
            "Color literals found outside theme.css. Use a token from theme.css or add a justified allowlist entry:" +
            Environment.NewLine + string.Join(Environment.NewLine, violations));
    }

    [Fact]
    public void ScanCssFiles_FindsStyleSheets()
    {
        // Arrange.
        var webRoot = Path.Combine(FindRepositoryRoot(), "Happie.Web");

        // Act.
        var files = Directory.EnumerateFiles(webRoot, "*.css", SearchOption.AllDirectories)
            .Where(x => !IsExcluded(x))
            .ToList();

        // Assert.
        Assert.True(files.Any(x => x.EndsWith(".razor.css")) && files.Any(x => x.EndsWith("app.css")));
    }

    [Fact]
    public void Allowlist_Entries_HaveReasons()
    {
        // Arrange.
        // Act.
        var entriesWithoutReason = Allowlist.Where(x => string.IsNullOrWhiteSpace(x.Reason)).ToList();

        // Assert.
        Assert.Empty(entriesWithoutReason);
    }

    [Fact]
    public void FindColorLiterals_LiteralsAndComments_ReportsOnlyLiterals()
    {
        // Arrange.
        var path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName() + ".css");
        File.WriteAllText(
            path,
            "/* color: #123456; */ #abc { margin: 0; } .a { color: #FFF; background: rgba(0, 0, 0, 0.5); border: 1px solid white; " +
            "outline: var(--color-border); fill: transparent; background-image: url(data:image/svg+xml;utf8,white); }");

        // Act.
        var literals = FindColorLiterals(path, Path.GetDirectoryName(path)!)
            .Select(x => x.Literal)
            .ToList();
        File.Delete(path);

        // Assert.
        Assert.Equal(new[] { "#fff", "rgba(", "white" }, literals);
    }

    private static IEnumerable<(string File, string Literal, string Declaration)> FindColorLiterals(string path, string webRoot)
    {
        var relativePath = Path.GetRelativePath(webRoot, path).Replace('\\', '/');
        var content = BlockComment.Replace(File.ReadAllText(path), string.Empty);

        foreach (Match declaration in Declaration.Matches(content))
        {
            var value = declaration.Groups["value"].Value;
            var withoutUrls = UrlFunction.Replace(value, string.Empty);
            var summary = Regex.Replace(declaration.Value, @"\s+", " ").Trim();
            if (summary.Length > 80)
                summary = summary[..80] + "...";

            foreach (Match match in HexLiteral.Matches(value))
                yield return (relativePath, match.Value.ToLowerInvariant(), summary);

            foreach (Match match in ColorFunction.Matches(withoutUrls))
                yield return (relativePath, match.Value.ToLowerInvariant(), summary);

            foreach (Match match in NamedColor.Matches(withoutUrls))
                yield return (relativePath, match.Value.ToLowerInvariant(), summary);
        }
    }

    private static bool IsAllowlisted(string file, string literal) =>
        Allowlist.Any(x => x.File == file && x.Literal == literal);

    private static bool IsExcluded(string path)
    {
        var normalized = path.Replace('\\', '/');
        return ExcludedDirectories.Any(x => normalized.Contains(x, StringComparison.OrdinalIgnoreCase));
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
