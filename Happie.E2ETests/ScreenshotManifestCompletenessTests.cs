using Happie.E2ETests.Screenshots;

namespace Happie.E2ETests;

// These tests need no browser. They read the Happie.Web source files and fail when a page or a modal has no state in the full screenshot manifest, so the manifests cannot silently fall behind the UI.
public class ScreenshotManifestCompletenessTests
{
    // Pages and components that are intentionally left out of the manifest, each with the reason. Keep the key equal to the component name. Leave this empty when every page and modal has a state.
    private static readonly Dictionary<string, string> Allowlist = new();

    [Fact]
    public void FindMissingStates_PagesWithRoute_EveryPageHasAManifestEntry()
    {
        // Arrange.
        var pageNames = FindComponentNames("Pages", x => x.Split('\n').Any(line => line.TrimStart().StartsWith("@page ", StringComparison.Ordinal)));
        var manifestPages = LoadManifestPages();

        // Act.
        var missing = FindMissing(pageNames, manifestPages, "page");

        // Assert.
        Assert.True(missing.Count == 0, string.Join(Environment.NewLine, missing));
    }

    [Fact]
    public void FindMissingStates_ModalsBuiltOnModalShell_EveryModalHasAManifestEntry()
    {
        // Arrange.
        var modalNames = FindComponentNames("Components", x => x.Contains("<ModalShell", StringComparison.Ordinal));
        var manifestPages = LoadManifestPages();

        // Act.
        var missing = FindMissing(modalNames, manifestPages, "modal");

        // Assert.
        Assert.True(missing.Count == 0, string.Join(Environment.NewLine, missing));
    }

    [Fact]
    public void Allowlist_EveryEntry_HasAReason()
    {
        // Arrange.
        var withoutReason = Allowlist.Where(x => string.IsNullOrWhiteSpace(x.Value)).Select(x => x.Key).ToList();

        // Act.
        var message = $"The allowlist entries without a reason: {string.Join(", ", withoutReason)}.";

        // Assert.
        Assert.True(withoutReason.Count == 0, message);
    }

    private static List<string> FindMissing(IEnumerable<string> componentNames, HashSet<string> manifestPages, string kind) =>
        componentNames
            .Where(x => !manifestPages.Contains(x) && !Allowlist.ContainsKey(x))
            .Select(x => $"The {kind} {x} has no screenshot state. Add a state for {x} to screenshot-manifest.json and the design manifest (see .kiro/steering/screenshot-comparison.md), or add it to the allowlist with a reason.")
            .ToList();

    private static HashSet<string> LoadManifestPages() =>
        ScreenshotManifest.Load(ScreenshotModes.Full).Select(x => x.Page).ToHashSet();

    private static List<string> FindComponentNames(string folder, Func<string, bool> matches)
    {
        var directory = Path.Combine(FindRepositoryRoot(), "Happie.Web", folder);

        return Directory.GetFiles(directory, "*.razor")
            .Where(x => matches(File.ReadAllText(x)))
            .Select(x => Path.GetFileNameWithoutExtension(x))
            .OrderBy(x => x)
            .ToList();
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Happie.slnx")))
            directory = directory.Parent;

        return directory?.FullName ?? throw new InvalidOperationException("Could not find Happie.slnx above the test output directory.");
    }
}
