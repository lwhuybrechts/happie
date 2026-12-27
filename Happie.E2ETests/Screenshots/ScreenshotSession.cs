using System.Text.Json;
using Happie.E2ETests.Infrastructure;
using Microsoft.Playwright;

namespace Happie.E2ETests.Screenshots;

/// <summary>Everything a state driver needs to reach one state on one device and to capture it.</summary>
public sealed class ScreenshotSession
{
    // Elements that show the time since a change. They differ on every run, so the screenshots replace their text with a fixed string.
    // Only the time part of the dish meta line is replaced, so the clock icon and the editor name stay.
    private static readonly string[] DynamicSelectors = [".history-section__time", ".dish-panel__meta-time"];

    // The text that replaces the relative times.
    private const string FixedRelativeTime = "5 min ago";

    // Replaces the relative times now and after every later change of the page. Mutation observer callbacks run before the browser paints.
    private const string ReplaceRelativeTimesScript = """
        (args) => {
            const replace = () => {
                for (const selector of args.selectors)
                    for (const element of document.querySelectorAll(selector))
                        if (element.textContent !== args.text)
                            element.textContent = args.text;
            };
            replace();
            new MutationObserver(replace).observe(document.body, { childList: true, subtree: true, characterData: true });
        }
        """;

    // How long a page may take to show the push banner after it has rendered.
    private const int PushBannerTimeoutMilliseconds = 3_000;

    // How long no API request may run before the page counts as settled.
    private const int QuietMilliseconds = 400;

    // The longest wait for a settled page. A state that holds a request on purpose (a loading state) never settles and waits this long.
    private const int SettleTimeoutMilliseconds = 3_000;

    private readonly string _outputDirectory;
    private readonly List<Func<Task>> _afterCapture = [];
    private int _runningApiRequests;

    public ScreenshotSession(HappieAppFixture fixture, IPage page, DeviceType device, ScreenshotManifestEntry entry, DateOnly date, string outputDirectory)
    {
        Fixture = fixture;
        Page = page;
        Device = device;
        Entry = entry;
        Date = date.ToString("yyyy-MM-dd");
        _outputDirectory = outputDirectory;

        Page.Request += (_, request) => TrackApiRequest(request, 1);
        Page.RequestFinished += (_, request) => TrackApiRequest(request, -1);
        Page.RequestFailed += (_, request) => TrackApiRequest(request, -1);
    }

    /// <summary>The running app and its API client.</summary>
    public HappieAppFixture Fixture { get; }

    /// <summary>The page of this state. Every state gets its own browser context.</summary>
    public IPage Page { get; }

    /// <summary>The device of this capture.</summary>
    public DeviceType Device { get; }

    /// <summary>The manifest entry that is being captured.</summary>
    public ScreenshotManifestEntry Entry { get; }

    /// <summary>The day this state works on, in the format of the day plan route.</summary>
    public string Date { get; }

    /// <summary>The path of the day plan page of this state's day.</summary>
    public string DayPlanPath => $"/day/{Date}";

    /// <summary>The file name suffix of the device.</summary>
    public string DeviceName => Device == DeviceType.Phone ? "phone" : "desktop";

    /// <summary>Looks up an element inside the visible day of the day plan carousel, which also renders the previous and next day.</summary>
    public ILocator InActivePanel(string selector) => Page.Locator($"{ModalScenarios.ActivePanelSelector} {selector}");

    /// <summary>Opens the day plan of this state's day and waits until it is ready for interaction.</summary>
    public async Task GotoDayPlanAsync()
    {
        await ModalScenarios.GotoDayPlanAsync(Page, DayPlanPath);
        await WaitForPushBannerAsync();
    }

    /// <summary>
    /// Waits until the layout shows its push banner. The layout adds the banner after the first render, so without this wait a later click or scroll
    /// happens before or after the banner pushes the page down, depending on timing. Pages without a banner (guest or logged-out sessions) wait briefly.
    /// </summary>
    public async Task WaitForPushBannerAsync()
    {
        try
        {
            await Page.Locator(".push-denied-banner, .push-enable-banner").First.WaitForAsync(new LocatorWaitForOptions { Timeout = PushBannerTimeoutMilliseconds });
        }
        catch (TimeoutException)
        {
            // The page shows no push banner, which is fine for sessions that never check the permission.
        }
    }

    /// <summary>Registers work that runs after the capture, for example to release a held API request.</summary>
    public void RunAfterCapture(Func<Task> work) => _afterCapture.Add(work);

    /// <summary>Runs the work that was registered for after the capture.</summary>
    public async Task FinishAsync()
    {
        foreach (var work in _afterCapture)
            await work();
    }

    /// <summary>Waits until no API request has run for a short time, or until the settle timeout passes when a state holds a request on purpose.</summary>
    public async Task WaitForQuietApiAsync()
    {
        var deadline = DateTime.UtcNow.AddMilliseconds(SettleTimeoutMilliseconds);
        var quietSince = DateTime.UtcNow;

        while (DateTime.UtcNow < deadline)
        {
            if (Volatile.Read(ref _runningApiRequests) > 0)
                quietSince = DateTime.UtcNow;
            else if ((DateTime.UtcNow - quietSince).TotalMilliseconds >= QuietMilliseconds)
                return;

            await Task.Delay(50);
        }
    }

    /// <summary>Waits until the open dialog is visible.</summary>
    public Task WaitForDialogAsync() => Page.Locator(ModalScenarios.DialogSelector).WaitForAsync();

    /// <summary>Writes the screenshot of the current page as {id}-{phone|desktop}.png.</summary>
    public async Task CaptureAsync()
    {
        Directory.CreateDirectory(_outputDirectory);

        // A write refreshes the day plan and its history in the background. Waiting until the API is quiet gives the same picture in every run.
        await WaitForQuietApiAsync();

        // The relative times differ on every run. A fixed text keeps the sets comparable without painting over the page.
        // A background refresh can render the real time again just before the screenshot, so an observer replaces it again before the next paint.
        await Page.EvaluateAsync(ReplaceRelativeTimesScript, new { selectors = DynamicSelectors, text = FixedRelativeTime });

        // After a click and a scroll the pointer may or may not still hover a button, depending on when the browser updates the hover state.
        // Moving it to the top left corner, where nothing reacts to hover, removes every hover style.
        await Page.Mouse.MoveAsync(1, 1);

        // The box is measured before the screenshot, with animations finished, so it matches the picture.
        var dialogBox = await GetDialogBoxAsync();

        var imagePath = Path.Combine(_outputDirectory, $"{Entry.Id}-{DeviceName}.png");
        await Page.ScreenshotAsync(new PageScreenshotOptions
        {
            Path = imagePath,
            Animations = ScreenshotAnimations.Disabled,
            Caret = ScreenshotCaret.Hide,
        });

        // A sidecar next to the picture holds the dialog box. A state without a dialog must not keep the sidecar of an earlier run.
        var sidecarPath = Path.ChangeExtension(imagePath, ".json");
        if (dialogBox is null)
            File.Delete(sidecarPath);
        else
            await File.WriteAllTextAsync(sidecarPath, JsonSerializer.Serialize(dialogBox));
    }

    // Returns the box of the open dialog in device pixels, or null when exactly one dialog is not open. With stacked dialogs the
    // box of one of them says nothing about the other, so the comparison falls back to the whole picture.
    private async Task<ScreenshotDialogBox?> GetDialogBoxAsync()
    {
        var dialogs = Page.Locator(ModalScenarios.DialogSelector);
        if (await dialogs.CountAsync() != 1)
            return null;

        var box = await dialogs.BoundingBoxAsync();
        if (box is null)
            return null;

        var scale = await Page.EvaluateAsync<double>("window.devicePixelRatio");
        var left = (int)Math.Round(box.X * scale);
        var top = (int)Math.Round(box.Y * scale);
        var right = (int)Math.Round((box.X + box.Width) * scale);
        var bottom = (int)Math.Round((box.Y + box.Height) * scale);

        return new ScreenshotDialogBox(left, top, right - left, bottom - top);
    }

    // Counts the API requests that are still running, so a capture can wait until the background refreshes have finished.
    private void TrackApiRequest(IRequest request, int change)
    {
        if (request.Url.Contains("/api/", StringComparison.Ordinal))
            Interlocked.Add(ref _runningApiRequests, change);
    }
}
