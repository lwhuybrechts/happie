using Happie.E2ETests.Screenshots;

namespace Happie.E2ETests;

// These tests need no browser. They keep the manifests and the state drivers in step, so a capture never fails halfway on a missing driver.
public class ScreenshotManifestConsistencyTests
{
    [Theory]
    [MemberData(nameof(ModeNames))]
    public void FindMissingDrivers_EveryMode_EveryManifestIdHasADriver(string modeName)
    {
        // Arrange.
        var entries = ScreenshotManifest.Load(ScreenshotModes.Find(modeName));

        // Act.
        var missing = ScreenshotStateRegistry.FindMissingDrivers(entries);

        // Assert.
        Assert.True(missing.Count == 0, string.Join(Environment.NewLine, missing));
    }

    [Fact]
    public void FindMismatches_FullMode_EveryDriverIsListed()
    {
        // Arrange.
        var entries = ScreenshotManifest.Load(ScreenshotModes.Full);

        // Act.
        var mismatches = ScreenshotStateRegistry.FindMismatches(entries);

        // Assert.
        Assert.True(mismatches.Count == 0, string.Join(Environment.NewLine, mismatches));
    }

    [Theory]
    [MemberData(nameof(ModeNames))]
    public void Load_EveryMode_EntriesExistUnchangedInFullManifest(string modeName)
    {
        // Arrange.
        var full = ScreenshotManifest.Load(ScreenshotModes.Full).ToDictionary(x => x.Id);

        // Act.
        var entries = ScreenshotManifest.Load(ScreenshotModes.Find(modeName));
        var differences = entries
            .Where(x => !full.TryGetValue(x.Id, out var fullEntry) || fullEntry != x)
            .Select(x => $"The state '{x.Id}' of mode '{modeName}' is missing from the full manifest or differs from it. Add or update it in both manifests.")
            .ToList();

        // Assert.
        Assert.True(differences.Count == 0, string.Join(Environment.NewLine, differences));
    }

    [Fact]
    public void Find_UnknownMode_ListsAvailableModes()
    {
        // Arrange.
        var expected = ScreenshotModes.All.Select(x => x.Name);

        // Act.
        var exception = Assert.Throws<InvalidOperationException>(() => ScreenshotModes.Find(null));

        // Assert.
        Assert.All(expected, x => Assert.Contains(x, exception.Message));
    }

    [Fact]
    public void Find_ChangedMode_ThrowsAndListsAvailableModes()
    {
        // Arrange.
        var expected = ScreenshotModes.All.Select(x => x.Name);

        // Act.
        var exception = Assert.Throws<InvalidOperationException>(() => ScreenshotModes.Find("changed"));

        // Assert.
        Assert.Equal(new[] { "full", "design", "focused" }, expected);
        Assert.All(expected, x => Assert.Contains(x, exception.Message));
    }

    [Fact]
    public void Find_FocusedMode_SelectsStateIdsFromTheFullManifest()
    {
        // Arrange.
        var expected = new ScreenshotMode("focused", ScreenshotSelection.FromStateIds, ScreenshotModes.Full.ManifestFileName, ScreenshotModes.Focused.Description);

        // Act.
        var mode = ScreenshotModes.Find("focused");

        // Assert.
        Assert.Equal(expected, mode);
    }

    [Fact]
    public void Select_FocusedModeWithIdAndPrefix_ReturnsMatchingFullManifestEntries()
    {
        // Arrange.
        var entries = ScreenshotManifest.Load(ScreenshotModes.Full);

        // Act.
        var selected = ScreenshotStateSelector.Select(ScreenshotModes.Focused, entries, ["settings-modal-default", "login"]);

        // Assert.
        Assert.Contains(selected, x => x.Id == "settings-modal-default");
        Assert.All(selected, x => Assert.True(x.Id == "settings-modal-default" || x.Id.StartsWith("login", StringComparison.Ordinal)));
    }

    [Fact]
    public void Select_FocusedModeWithoutStates_ThrowsAndListsAvailableIds()
    {
        // Arrange.
        var entries = ScreenshotManifest.Load(ScreenshotModes.Full);

        // Act.
        var exception = Assert.Throws<InvalidOperationException>(() => ScreenshotStateSelector.Select(ScreenshotModes.Focused, entries, []));

        // Assert.
        Assert.Contains(ScreenshotSettings.StatesVariable, exception.Message);
        Assert.All(entries, x => Assert.Contains(x.Id, exception.Message));
    }

    [Theory]
    [InlineData("focused")]
    [InlineData("full")]
    public void Select_PrefixWithoutMatch_ThrowsAndListsAvailableIds(string modeName)
    {
        // Arrange.
        var mode = ScreenshotModes.Find(modeName);
        var entries = ScreenshotManifest.Load(mode);

        // Act.
        var exception = Assert.Throws<InvalidOperationException>(() => ScreenshotStateSelector.Select(mode, entries, ["no-such-state"]));

        // Assert.
        Assert.Contains("no-such-state", exception.Message);
        Assert.All(entries, x => Assert.Contains(x.Id, exception.Message));
    }

    [Theory]
    [MemberData(nameof(ModeNames))]
    public void Find_EveryMode_ManifestFileNameIsLiteralInRegistrySource(string modeName)
    {
        // Arrange.
        var mode = ScreenshotModes.Find(modeName);
        var source = File.ReadAllText(Path.Combine(FindRepositoryRoot(), "Happie.E2ETests", "Screenshots", "ScreenshotModes.cs"));
        var expected = $"new(\"{mode.Name}\", ScreenshotSelection.{mode.Selection}, \"{mode.ManifestFileName}\"";

        // Act.
        var isListed = source.Contains(expected, StringComparison.Ordinal);

        // Assert.
        Assert.True(isListed, $"New-ScreenshotIndex.ps1 reads the entry of mode '{mode.Name}' from ScreenshotModes.cs. Keep it on one line as {expected}.");
    }

    public static IEnumerable<TheoryDataRow<string>> ModeNames() =>
        ScreenshotModes.All.Select(x => new TheoryDataRow<string>(x.Name));

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Happie.slnx")))
            directory = directory.Parent;

        return directory?.FullName ?? throw new InvalidOperationException("Could not find Happie.slnx above the test output directory.");
    }
}
