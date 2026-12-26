using Happie.E2ETests.Infrastructure;
using Microsoft.Playwright;

namespace Happie.E2ETests;

public class ThemeTests : E2ETestBase
{
    private const string SettingsButtonSelector = "button[aria-label='Open settings']:visible";

    public ThemeTests(HappieAppFixture fixture) : base(fixture)
    {
    }

    public static TheoryData<DeviceType> Devices => new(Enum.GetValues<DeviceType>());

    public static TheoryData<ColorScheme, string, DeviceType> DeviceSchemes
    {
        get
        {
            var data = new TheoryData<ColorScheme, string, DeviceType>();
            foreach (var device in Enum.GetValues<DeviceType>())
            {
                data.Add(ColorScheme.Light, "light", device);
                data.Add(ColorScheme.Dark, "dark", device);
            }

            return data;
        }
    }

    [Theory]
    [MemberData(nameof(DeviceSchemes))]
    public async Task Load_SystemPreference_FollowsDeviceScheme(ColorScheme scheme, string expectedTheme, DeviceType device)
    {
        // Arrange.
        var page = await NewPageAsync(device);
        await page.EmulateMediaAsync(new() { ColorScheme = scheme });

        // Act.
        await GotoCalendarAsync(page);

        // Assert.
        Assert.Equal(expectedTheme, await GetThemeAsync(page));
    }

    [Theory]
    [MemberData(nameof(Devices))]
    public async Task EmulateMedia_SystemPreference_ChangesThemeWithoutReload(DeviceType device)
    {
        // Arrange.
        var page = await NewPageAsync(device);
        await page.EmulateMediaAsync(new() { ColorScheme = ColorScheme.Light });
        await GotoCalendarAsync(page);
        await page.EvaluateAsync("window.__themeNoReloadMarker = true");

        // Act.
        await page.EmulateMediaAsync(new() { ColorScheme = ColorScheme.Dark });

        // Assert.
        await WaitForThemeAsync(page, "dark");
        Assert.True(await page.EvaluateAsync<bool>("window.__themeNoReloadMarker === true"));
    }

    [Theory]
    [MemberData(nameof(Devices))]
    public async Task EmulateMedia_ExplicitPreference_IgnoresDeviceScheme(DeviceType device)
    {
        // Arrange.
        var page = await NewPageAsync(device);
        await page.EmulateMediaAsync(new() { ColorScheme = ColorScheme.Light });
        await GotoCalendarAsync(page);
        await SelectThemeAsync(page, "Use the light appearance");

        // Act.
        await page.EmulateMediaAsync(new() { ColorScheme = ColorScheme.Dark });

        // Assert.
        await page.WaitForTimeoutAsync(300);
        Assert.Equal("light", await GetThemeAsync(page));
    }

    [Theory]
    [MemberData(nameof(Devices))]
    public async Task SettingsModal_SelectDarkThenLight_SwitchesThemeWithoutReload(DeviceType device)
    {
        // Arrange.
        var page = await NewPageAsync(device);
        await page.EmulateMediaAsync(new() { ColorScheme = ColorScheme.Light });
        await GotoCalendarAsync(page);
        await page.EvaluateAsync("window.__themeNoReloadMarker = true");

        // Act.
        await SelectThemeAsync(page, "Use the dark appearance");
        await WaitForThemeAsync(page, "dark");
        var darkPressed = await page.Locator("button[aria-label='Use the dark appearance']").GetAttributeAsync("aria-pressed");
        await page.Locator("button[aria-label='Use the light appearance']").ClickAsync();

        // Assert.
        await WaitForThemeAsync(page, "light");
        Assert.True(await page.EvaluateAsync<bool>("window.__themeNoReloadMarker === true"));
        Assert.Equal("true", darkPressed);
    }

    [Theory]
    [MemberData(nameof(Devices))]
    public async Task Reload_ExplicitDarkPreference_KeepsDarkTheme(DeviceType device)
    {
        // Arrange.
        var page = await NewPageAsync(device);
        await page.EmulateMediaAsync(new() { ColorScheme = ColorScheme.Light });
        await GotoCalendarAsync(page);
        await SelectThemeAsync(page, "Use the dark appearance");
        await WaitForThemeAsync(page, "dark");

        // Act.
        await page.ReloadAsync();
        await page.Locator(".calendar-grid").WaitForAsync();

        // Assert.
        Assert.Equal("dark", await GetThemeAsync(page));
        Assert.Equal("dark", await page.EvaluateAsync<string>("localStorage.getItem('theme')"));
    }

    [Theory]
    [MemberData(nameof(Devices))]
    public async Task Load_StoredDarkPreference_AppliesThemeBeforeBlazorStarts(DeviceType device)
    {
        // Arrange.
        var page = await NewPageAsync(device);
        await page.GotoAsync("/calendar");
        await page.EvaluateAsync("localStorage.setItem('theme', 'dark')");
        var blazorRelease = new TaskCompletionSource();
        await page.RouteAsync("**/_framework/blazor.webassembly*.js", async route =>
        {
            await blazorRelease.Task;
            await route.ContinueAsync();
        });

        // Act.
        await page.ReloadAsync(new() { WaitUntil = WaitUntilState.Commit });
        await page.WaitForFunctionAsync("document.documentElement.dataset.theme === 'dark'");

        // Assert.
        var blazorStarted = await page.EvaluateAsync<bool>("typeof window.Blazor !== 'undefined'");
        var theme = await GetThemeAsync(page);
        blazorRelease.SetResult();
        Assert.Equal("dark", theme);
        Assert.False(blazorStarted);
    }

    [Theory]
    [MemberData(nameof(DeviceSchemes))]
    public async Task Load_WhileBlazorLoads_LoadingScreenBackgroundFollowsTheme(ColorScheme scheme, string expectedTheme, DeviceType device)
    {
        // Arrange.
        var page = await NewPageAsync(device);
        await page.EmulateMediaAsync(new() { ColorScheme = scheme });
        var blazorRelease = new TaskCompletionSource();
        await page.RouteAsync("**/_framework/blazor.webassembly*.js", async route =>
        {
            await blazorRelease.Task;
            await route.ContinueAsync();
        });

        // Act.
        await page.GotoAsync("/calendar", new() { WaitUntil = WaitUntilState.Commit });
        await page.WaitForFunctionAsync($"document.documentElement.dataset.theme === '{expectedTheme}'");
        await page.Locator("#app .loading-progress").WaitForAsync();

        // Assert.
        var background = await page.EvaluateAsync<string>("getComputedStyle(document.documentElement).backgroundColor");
        var expectedBackground = expectedTheme == "dark" ? "rgb(18, 18, 18)" : "rgb(232, 238, 244)";
        blazorRelease.SetResult();
        Assert.Equal(expectedBackground, background);
    }

    [Theory]
    [MemberData(nameof(Devices))]
    public async Task ThemeChange_Always_UpdatesThemeColorMeta(DeviceType device)
    {
        // Arrange.
        var page = await NewPageAsync(device);
        await page.EmulateMediaAsync(new() { ColorScheme = ColorScheme.Light });
        await GotoCalendarAsync(page);
        var lightColor = await GetThemeColorAsync(page);

        // Act.
        await SelectThemeAsync(page, "Use the dark appearance");
        await WaitForThemeAsync(page, "dark");
        var darkColor = await GetThemeColorAsync(page);
        await page.EmulateMediaAsync(new() { ColorScheme = ColorScheme.Light });
        await SelectThemeAsync(page, "Use the device appearance");
        await WaitForThemeAsync(page, "light");
        await page.EmulateMediaAsync(new() { ColorScheme = ColorScheme.Dark });
        await WaitForThemeAsync(page, "dark");
        var systemDarkColor = await GetThemeColorAsync(page);

        // Assert.
        Assert.Equal("#ffffff", lightColor);
        Assert.Equal("#121212", darkColor);
        Assert.Equal("#121212", systemDarkColor);
    }

    [Theory]
    [MemberData(nameof(Devices))]
    public async Task Reload_Offline_KeepsStoredTheme(DeviceType device)
    {
        // Arrange.
        var page = await NewPageAsync(device);
        await page.EmulateMediaAsync(new() { ColorScheme = ColorScheme.Light });
        await GotoCalendarAsync(page);
        await SelectThemeAsync(page, "Use the dark appearance");
        await WaitForThemeAsync(page, "dark");

        // The development service worker does not cache, so the page and its assets are replayed from a recording.
        var recorded = new Dictionary<string, IAPIResponse>();
        var offline = false;
        await page.RouteAsync("**/*", async route =>
        {
            var url = route.Request.Url;
            if (offline)
            {
                if (recorded.TryGetValue(url, out var cached))
                    await route.FulfillAsync(new() { Response = cached });
                else
                    await route.AbortAsync();
                return;
            }

            var response = await route.FetchAsync();
            recorded[url] = response;
            await route.FulfillAsync(new() { Response = response });
        });
        await page.ReloadAsync();
        await page.Locator(".calendar-grid").WaitForAsync();

        // Act.
        offline = true;
        await page.Context.SetOfflineAsync(true);
        await page.ReloadAsync(new() { WaitUntil = WaitUntilState.Commit });
        await page.WaitForFunctionAsync("document.documentElement.dataset.theme === 'dark'");

        // Assert.
        Assert.Equal("#121212", await GetThemeColorAsync(page));
    }

    [Theory]
    [MemberData(nameof(Devices))]
    public async Task SettingsModal_SelectThemeOffline_AppliesThemeWithoutNetwork(DeviceType device)
    {
        // Arrange.
        var page = await NewPageAsync(device);
        await page.EmulateMediaAsync(new() { ColorScheme = ColorScheme.Light });
        await GotoCalendarAsync(page);
        await page.Context.SetOfflineAsync(true);

        // Act.
        await SelectThemeAsync(page, "Use the dark appearance");

        // Assert.
        await WaitForThemeAsync(page, "dark");
    }

    // Opens the calendar page, which is light on data and does not swipe, and waits until Blazor has rendered it.
    private static async Task GotoCalendarAsync(IPage page)
    {
        await page.GotoAsync("/calendar");
        await page.Locator(".calendar-grid").WaitForAsync();
    }

    // Opens the settings dialog when needed and presses a theme button by its accessible name.
    private static async Task SelectThemeAsync(IPage page, string ariaLabel)
    {
        var button = page.Locator($"button[aria-label='{ariaLabel}']");
        if (!await button.IsVisibleAsync())
        {
            await page.Locator(SettingsButtonSelector).First.ClickAsync();
            await page.Locator(ModalScenarios.DialogSelector).WaitForAsync();
        }

        await button.ClickAsync();
    }

    private static Task<string> GetThemeAsync(IPage page) =>
        page.EvaluateAsync<string>("document.documentElement.dataset.theme");

    private static Task<string> GetThemeColorAsync(IPage page) =>
        page.EvaluateAsync<string>("document.querySelector('meta[name=\"theme-color\"]').getAttribute('content').toLowerCase()");

    private static Task WaitForThemeAsync(IPage page, string theme) =>
        page.WaitForFunctionAsync($"document.documentElement.dataset.theme === '{theme}'");
}
