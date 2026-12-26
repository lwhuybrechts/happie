using System.Globalization;
using Bunit;
using Happie.Web.Components;
using Happie.Web.Services;
using Happie.Web.Theme;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.JSInterop;

namespace Happie.Web.Tests.Components;

public class ThemeSwitcherTests : BunitContext
{
    private readonly ThemeService _themeService;

    public ThemeSwitcherTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddLocalization();

        _themeService = new ThemeService(JSInterop.JSRuntime, NullLogger<ThemeService>.Instance);
        Services.AddSingleton(_themeService);
    }

    [Theory]
    [InlineData(ThemePreference.System, "true", "false", "false")]
    [InlineData(ThemePreference.Light, "false", "true", "false")]
    [InlineData(ThemePreference.Dark, "false", "false", "true")]
    public async Task Render_PreferenceSet_MarksOnlyMatchingButtonPressed(
        ThemePreference preference,
        string systemPressed,
        string lightPressed,
        string darkPressed)
    {
        // Arrange.
        await _themeService.SetPreferenceAsync(preference);

        // Act.
        var cut = Render<ThemeSwitcher>();

        // Assert.
        var actual = cut.FindAll("button").Select(x => x.GetAttribute("aria-pressed")).ToList();
        Assert.Equal(new List<string?> { systemPressed, lightPressed, darkPressed }, actual);
    }

    [Fact]
    public void Render_Always_RendersGroupWithThreeButtons()
    {
        // Arrange.
        SetupCulture("en");

        // Act.
        var cut = Render<ThemeSwitcher>();

        // Assert.
        var group = cut.Find("div.theme-switcher[role='group'][aria-label]");
        Assert.Equal(3, group.QuerySelectorAll("button").Length);
    }

    [Theory]
    [InlineData("en", "Appearance", "System", "Use the device appearance", "Light", "Use the light appearance", "Dark", "Use the dark appearance")]
    [InlineData("nl", "Weergave", "Systeem", "Gebruik de weergave van het apparaat", "Licht", "Gebruik de lichte weergave", "Donker", "Gebruik de donkere weergave")]
    public void Render_Culture_ShowsLocalizedLabels(
        string culture,
        string groupLabel,
        string systemText,
        string systemAriaLabel,
        string lightText,
        string lightAriaLabel,
        string darkText,
        string darkAriaLabel)
    {
        // Arrange.
        SetupCulture(culture);

        // Act.
        var cut = Render<ThemeSwitcher>();

        // Assert.
        var buttons = cut.FindAll("button");
        var actual = new List<string?>
        {
            cut.Find("div.theme-switcher").GetAttribute("aria-label"),
            buttons[0].TextContent.Trim(), buttons[0].GetAttribute("aria-label"),
            buttons[1].TextContent.Trim(), buttons[1].GetAttribute("aria-label"),
            buttons[2].TextContent.Trim(), buttons[2].GetAttribute("aria-label"),
        };
        var expected = new List<string?>
        {
            groupLabel,
            systemText, systemAriaLabel,
            lightText, lightAriaLabel,
            darkText, darkAriaLabel,
        };
        Assert.Equal(expected, actual);
    }

    [Theory]
    [InlineData(0, ThemePreference.System, "system")]
    [InlineData(1, ThemePreference.Light, "light")]
    [InlineData(2, ThemePreference.Dark, "dark")]
    public void Click_Button_CallsSetPreferenceAsync(int buttonIndex, ThemePreference expectedPreference, string expectedStorageValue)
    {
        // Arrange.
        var cut = Render<ThemeSwitcher>();

        // Act.
        cut.FindAll("button")[buttonIndex].Click();

        // Assert.
        var applyInvocation = JSInterop.Invocations.Single(x => x.Identifier == "happie.theme.apply");
        Assert.Equal(
            (expectedPreference, expectedStorageValue),
            (_themeService.CurrentPreference, applyInvocation.Arguments[0]?.ToString()));
    }

    [Fact]
    public void Click_DarkButton_UpdatesPressedState()
    {
        // Arrange.
        var cut = Render<ThemeSwitcher>();

        // Act.
        cut.FindAll("button")[2].Click();

        // Assert.
        var actual = cut.FindAll("button").Select(x => x.GetAttribute("aria-pressed")).ToList();
        Assert.Equal(new List<string?> { "false", "false", "true" }, actual);
    }

    private static void SetupCulture(string culture)
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(culture);
    }
}
