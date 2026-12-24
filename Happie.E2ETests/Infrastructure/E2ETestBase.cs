using Microsoft.Playwright;

namespace Happie.E2ETests.Infrastructure;

/// <summary>Base class that opens fresh, logged-in pages for a test and closes them afterwards.</summary>
public abstract class E2ETestBase : IAsyncLifetime
{
    private readonly List<IPage> _pages = [];

    protected E2ETestBase(HappieAppFixture fixture)
    {
        Fixture = fixture;
    }

    protected HappieAppFixture Fixture { get; }

    public Task InitializeAsync()
    {
        return Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        foreach (var page in _pages)
            await page.Context.CloseAsync();
    }

    /// <summary>Opens a logged-in page for the device. A height overrides the device's default height.</summary>
    protected async Task<IPage> NewPageAsync(DeviceType device, int? height = null)
    {
        var page = await Fixture.NewPageAsync(device, height);
        _pages.Add(page);
        return page;
    }

    /// <summary>Returns the bounding box of the first element that matches the selector.</summary>
    protected static async Task<LocatorBoundingBoxResult> GetBoundingBoxAsync(IPage page, string selector)
    {
        return await page.Locator(selector).First.BoundingBoxAsync()
            ?? throw new InvalidOperationException($"'{selector}' has no bounding box. Is it visible?");
    }

    /// <summary>Waits until the page body is locked against scrolling.</summary>
    protected static async Task WaitForScrollLockedAsync(IPage page)
    {
        await page.WaitForFunctionAsync("document.body.style.overflow === 'hidden'");
    }

    /// <summary>Waits until the page body can scroll again.</summary>
    protected static async Task WaitForScrollUnlockedAsync(IPage page)
    {
        await page.WaitForFunctionAsync("document.body.style.overflow === ''");
    }
}
