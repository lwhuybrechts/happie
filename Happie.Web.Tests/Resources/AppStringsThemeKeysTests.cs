using System.Xml.Linq;

namespace Happie.Web.Tests.Resources;

public class AppStringsThemeKeysTests
{
    private static readonly string ResourcesPath = Path.Combine(AppContext.BaseDirectory, "Resources");

    [Theory]
    [MemberData(nameof(ThemeKeys))]
    public void ResourceFile_ThemeKeyInDutch_IsNonEmpty(string key)
    {
        // Arrange.
        var values = LoadValues("AppStrings.resx");

        // Act.
        var found = values.TryGetValue(key, out var value);

        // Assert.
        Assert.True(found && !string.IsNullOrWhiteSpace(value), $"Key '{key}' is missing or empty in AppStrings.resx.");
    }

    [Theory]
    [MemberData(nameof(ThemeKeys))]
    public void ResourceFile_ThemeKeyInEnglish_IsNonEmpty(string key)
    {
        // Arrange.
        var values = LoadValues("AppStrings.en.resx");

        // Act.
        var found = values.TryGetValue(key, out var value);

        // Assert.
        Assert.True(found && !string.IsNullOrWhiteSpace(value), $"Key '{key}' is missing or empty in AppStrings.en.resx.");
    }

    public static TheoryData<string> ThemeKeys() =>
        new()
        {
            "Theme_Appearance",
            "Theme_System",
            "Theme_Light",
            "Theme_Dark",
            "Theme_SystemAriaLabel",
            "Theme_LightAriaLabel",
            "Theme_DarkAriaLabel",
            "Settings_Title",
            "Settings_ButtonAriaLabel",
            "Settings_Language",
            "Settings_Appearance",
            "Settings_Version",
            "ReleaseNotes_Title",
            "ReleaseNotes_Back",
            "ReleaseNotes_Empty",
            "ReleaseNotes_LoadFailed",
            "VersionLink_AriaLabel",
            "WhatsNew_Title",
            "WhatsNew_ShowPrevious",
            "WhatsNew_HintDesktop",
            "WhatsNew_HintMobile",
            "WhatsNew_Close",
        };

    private static Dictionary<string, string> LoadValues(string resxFileName)
    {
        var fullPath = Path.Combine(ResourcesPath, resxFileName);
        return XDocument.Load(fullPath)
            .Descendants("data")
            .Where(x => x.Attribute("name") != null)
            .ToDictionary(x => x.Attribute("name")!.Value, x => x.Element("value")?.Value ?? string.Empty);
    }
}
