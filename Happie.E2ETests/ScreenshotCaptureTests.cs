using Happie.E2ETests.Infrastructure;
using Happie.E2ETests.Screenshots;
using Microsoft.Playwright;

namespace Happie.E2ETests;

// Captures a screenshot set for a visual review (see .kiro/steering/screenshot-comparison.md). The pipeline never runs these tests: they are skipped unless the
// environment variable HAPPIE_SCREENSHOT_LABEL is set to a set label. For example:
//   $env:HAPPIE_SCREENSHOT_LABEL = "before"; dotnet test --project Happie.E2ETests --filter-trait "Category=Screenshots"
// HAPPIE_SCREENSHOT_MODE selects the mode (see ScreenshotModes), which decides the manifest in the Screenshots folder, so every set of a mode contains the same files.
[Trait("Category", "Screenshots")]
public class ScreenshotCaptureTests
{
    private const string SkipReason = "Screenshot capture runs on request. Set HAPPIE_SCREENSHOT_LABEL to a set label.";

    private readonly HappieAppFixture _fixture;

    public ScreenshotCaptureTests(HappieAppFixture fixture)
    {
        _fixture = fixture;
    }

    // Runs alone: the states of a device share the fixed days, so they must not run next to other tests.
    [Fact(DisableParallelization = true, Skip = SkipReason, SkipUnless = nameof(ScreenshotSettings.IsEnabled), SkipType = typeof(ScreenshotSettings))]
    public async Task CaptureAsync_ManifestStates_WritesOnePngPerStateAndDevice()
    {
        // Arrange.
        var label = ScreenshotSettings.Label;
        var mode = ScreenshotSettings.Mode;
        var entries = ScreenshotStateSelector.Select(mode, ScreenshotManifest.Load(mode), ScreenshotSettings.StatePrefixes);
        var devices = ScreenshotSettings.Devices;
        var mismatches = ScreenshotStateRegistry.FindMissingDrivers(entries);
        Assert.True(mismatches.Count == 0, $"The screenshot manifest of mode '{mode.Name}' and the state drivers differ:{Environment.NewLine}{string.Join(Environment.NewLine, mismatches)}");

        // A state keeps the day it has in the full manifest, so it looks the same in every mode.
        var fullIds = ScreenshotManifest.Load(ScreenshotModes.Full).Select(x => x.Id).ToList();

        var outputDirectory = ScreenshotSettings.GetOutputDirectory(_fixture.RepositoryRoot, label);
        if (Directory.Exists(outputDirectory) && !ScreenshotSettings.IsFiltered)
            Directory.Delete(outputDirectory, recursive: true);

        var failures = new List<string>();
        var skipped = new List<string>();

        // Every run, whatever the label, mode or filter, starts from the same household: leftovers of earlier runs and manual use are removed first.
        await ScreenshotDataReset.ResetHouseholdAsync(_fixture);

        // The saved dishes and guests of the statistics states stay in the database, so every state sees them, also in a filtered run.
        await ScreenshotStatsSeed.EnsurePersistentAsync(_fixture);

        // The public dishes of two other households stay in the database too, because the panel and the page of the public dishes show them.
        await ScreenshotPublicDishSeed.EnsureAsync(_fixture);

        // Act.
        foreach (var device in devices)
        {
            await ScreenshotDataReset.ClearAsync();

            foreach (var entry in entries)
                await CaptureStateAsync(device, entry, ScreenshotDates.ForIndex(fullIds.IndexOf(entry.Id)), label, outputDirectory, failures, skipped);
        }

        // Assert.
        var report = $"Skipped optional states: {(skipped.Count == 0 ? "none" : string.Join(", ", skipped))}.";
        Assert.True(failures.Count == 0, $"{failures.Count} screenshot states could not be reached. {report}{Environment.NewLine}{string.Join(Environment.NewLine, failures)}");
    }

    private async Task CaptureStateAsync(
        DeviceType device,
        ScreenshotManifestEntry entry,
        DateOnly date,
        string label,
        string outputDirectory,
        List<string> failures,
        List<string> skipped)
    {
        var page = await _fixture.NewPageAsync(device, loggedIn: entry.LoggedIn);

        try
        {
            await PreparePageAsync(page);

            var session = new ScreenshotSession(_fixture, page, device, entry, date, outputDirectory);
            try
            {
                await ScreenshotStateRegistry.Drivers[entry.Id](session);
                await session.CaptureAsync();
            }
            finally
            {
                await session.FinishAsync();
            }
        }
        catch (ScreenshotStateUnavailableException exception) when (entry.Optional)
        {
            skipped.Add($"{entry.Id} ({device}): {exception.Message}");
        }
        catch (Exception exception)
        {
            // A picture of the page where the state failed shows what the app displayed instead.
            var failurePath = Path.Combine(outputDirectory, "failed", $"{entry.Id}-{(device == DeviceType.Phone ? "phone" : "desktop")}.png");
            await page.ScreenshotAsync(new PageScreenshotOptions { Path = failurePath });

            var firstLine = exception.Message.Split('\n')[0].Trim();
            failures.Add($"{entry.Id} ({device}): the state could not be reached. {firstLine}");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    // Fixes the clock, so every set shows the same dates, and applies the theme of the set before the app starts.
    private static async Task PreparePageAsync(IPage page)
    {
        await page.Clock.SetFixedTimeAsync(ScreenshotDates.FixedInstant.UtcDateTime);

        // Light and dark store the preference. System stores nothing and lets the emulated device appearance (dark) decide.
        var theme = ScreenshotSettings.Theme;
        await page.EmulateMediaAsync(new PageEmulateMediaOptions { ColorScheme = theme == "system" ? ColorScheme.Dark : ColorScheme.Light });
        page.SetDefaultTimeout(15_000);

        if (theme != "system")
            await page.Context.AddInitScriptAsync($"localStorage.setItem('theme', '{theme}');");

        // A headless browser answers the notification permission differently per run. Every state sees "denied" (the denied banner), unless its
        // driver fixes another answer with a later script, as the push banner states do.
        // Playwright does not define the order of context and page scripts, so the getter reads the answer of the driver when there is one.
        await page.Context.AddInitScriptAsync(
            "Object.defineProperty(Notification, 'permission', { get: () => window.__happiePermission ?? 'denied', configurable: true });");
    }
}
