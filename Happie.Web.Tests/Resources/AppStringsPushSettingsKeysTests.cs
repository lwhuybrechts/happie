using System.Xml.Linq;
using Happie.Shared.Domain;

namespace Happie.Web.Tests.Resources;

public class AppStringsPushSettingsKeysTests
{
    private static readonly string ResourcesPath = Path.Combine(AppContext.BaseDirectory, "Resources");

    [Theory]
    [MemberData(nameof(PushSettingsKeys))]
    public void ResourceFile_PushSettingsKeyInDutch_IsNonEmpty(string key)
    {
        // Arrange.
        var values = LoadValues("AppStrings.resx");

        // Act.
        var found = values.TryGetValue(key, out var value);

        // Assert.
        Assert.True(found && !string.IsNullOrWhiteSpace(value), $"Key '{key}' is missing or empty in AppStrings.resx.");
    }

    [Theory]
    [MemberData(nameof(PushSettingsKeys))]
    public void ResourceFile_PushSettingsKeyInEnglish_IsNonEmpty(string key)
    {
        // Arrange.
        var values = LoadValues("AppStrings.en.resx");

        // Act.
        var found = values.TryGetValue(key, out var value);

        // Assert.
        Assert.True(found && !string.IsNullOrWhiteSpace(value), $"Key '{key}' is missing or empty in AppStrings.en.resx.");
    }

    [Fact]
    public void ResourceFiles_PushSettingsAndNudgeResultKeys_ExistInBothLanguages()
    {
        // Arrange.
        var dutchKeys = LoadValues("AppStrings.resx").Keys.Where(IsPushKey).ToHashSet();
        var englishKeys = LoadValues("AppStrings.en.resx").Keys.Where(IsPushKey).ToHashSet();

        // Act.
        var differences = dutchKeys.Except(englishKeys).Concat(englishKeys.Except(dutchKeys)).Order().ToList();

        // Assert.
        Assert.Empty(differences);
    }

    public static TheoryData<string> PushSettingsKeys()
    {
        var keys = new List<string>
        {
            "Settings_PushNotifications",
            "Settings_MoreSettings",
            "PushSettings_Title",
            "PushSettings_BackAriaLabel",
            "PushMenu_BackAriaLabel",
            "PushMenu_DeviceEntry",
            "PushMenu_DeviceDescription",
            "PushMenu_TypesEntry",
            "PushMenu_TypesDescription",
            "PushDevice_Title",
            "PushTypes_Title",
            "PushTypes_DeviceHintBefore",
            "PushTypes_DeviceHintLink",
            "PushTypes_DeviceHintAfter",
            "PushSettings_StatusEnabled",
            "PushSettings_StatusNotEnabled",
            "PushSettings_StatusDenied",
            "PushSettings_StatusUnsupported",
            "PushSettings_HelpLink",
            "PushSettings_EnableButton",
            "PushSettings_DisableButton",
            "PushSettings_EnableError",
            "PushSettings_DisableError",
            "PushSettings_OfflineNotice",
            "PushSettings_OfflineNotLoaded",
            "PushSettings_LoadError",
            "PushSettings_SaveError",
            "PushSettings_ToggleAriaLabel",
            "PushSettings_ScopeAriaLabel",
            "NudgeResult_HeadingNoneSent",
            "NudgeResult_HeadingPartial",
            "NudgeResult_SkippedHeading",
            "NudgeResult_ReceivedHeading",
            "NudgeResult_Reason_PushNotEnabled",
            "NudgeResult_Reason_TypeDisabled",
            "NudgeResult_Reason_Unknown",
            "NudgeResult_Suggestion",
            "NudgeResult_SuggestionSingle",
            "NudgeResult_Close",
        };
        keys.AddRange(Enum.GetValues<DateScope>().Select(x => $"PushSettings_Scope_{x}"));
        keys.AddRange(Enum.GetValues<NotificationType>().Select(x => $"PushSettings_Type_{x}_Name"));
        keys.AddRange(Enum.GetValues<NotificationType>().Select(x => $"PushSettings_Type_{x}_Description"));

        var data = new TheoryData<string>();
        foreach (var key in keys)
            data.Add(key);

        return data;
    }

    private static bool IsPushKey(string key) =>
        key.StartsWith("PushSettings_", StringComparison.Ordinal)
        || key.StartsWith("PushMenu_", StringComparison.Ordinal)
        || key.StartsWith("PushDevice_", StringComparison.Ordinal)
        || key.StartsWith("PushTypes_", StringComparison.Ordinal)
        || key.StartsWith("NudgeResult_", StringComparison.Ordinal)
        || key == "Settings_PushNotifications"
        || key == "Settings_MoreSettings";

    private static Dictionary<string, string> LoadValues(string resxFileName)
    {
        var fullPath = Path.Combine(ResourcesPath, resxFileName);
        return XDocument.Load(fullPath)
            .Descendants("data")
            .Where(x => x.Attribute("name") != null)
            .ToDictionary(x => x.Attribute("name")!.Value, x => x.Element("value")?.Value ?? string.Empty);
    }
}
