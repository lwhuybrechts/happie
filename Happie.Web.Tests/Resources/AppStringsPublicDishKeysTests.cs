using System.Xml.Linq;

namespace Happie.Web.Tests.Resources;

public class AppStringsPublicDishKeysTests
{
    private static readonly string ResourcesPath = Path.Combine(AppContext.BaseDirectory, "Resources");

    private static readonly string[] PublicDishPrefixes = ["PublicDishes_", "DishVariantPicker_", "DishPreview_", "DishCompare_"];

    [Theory]
    [InlineData("AppStrings.resx")]
    [InlineData("AppStrings.en.resx")]
    public void ResourceFile_PublicDishKeys_AreNonEmpty(string resxFileName)
    {
        // Arrange.
        var values = LoadValues(resxFileName);

        // Act.
        var emptyKeys = values
            .Where(x => PublicDishPrefixes.Any(prefix => x.Key.StartsWith(prefix, StringComparison.Ordinal)))
            .Where(x => string.IsNullOrWhiteSpace(x.Value))
            .Select(x => x.Key)
            .ToList();

        // Assert.
        Assert.Empty(emptyKeys);
    }

    [Fact]
    public void ResourceFiles_PublicDishKeys_ExistInBothLocales()
    {
        // Arrange.
        var dutchKeys = LoadPublicDishKeys("AppStrings.resx");
        var englishKeys = LoadPublicDishKeys("AppStrings.en.resx");

        // Act.
        var differences = dutchKeys.Except(englishKeys).Concat(englishKeys.Except(dutchKeys)).ToList();

        // Assert.
        Assert.Empty(differences);
    }

    [Theory]
    [InlineData("AppStrings.resx")]
    [InlineData("AppStrings.en.resx")]
    public void ResourceFile_PublicDishKeys_IncludeKeysOfEveryPrefix(string resxFileName)
    {
        // Arrange.
        var keys = LoadPublicDishKeys(resxFileName);

        // Act.
        var missingPrefixes = PublicDishPrefixes.Where(prefix => !keys.Any(x => x.StartsWith(prefix, StringComparison.Ordinal))).ToList();

        // Assert.
        Assert.Empty(missingPrefixes);
    }

    [Theory]
    [InlineData("AppStrings.resx")]
    [InlineData("AppStrings.en.resx")]
    public void ResourceFile_ExplanationFutureKey_IsRemoved(string resxFileName)
    {
        // Arrange.
        var values = LoadValues(resxFileName);

        // Act.
        var hasKey = values.ContainsKey("SavedDishes_ExplanationFuture");

        // Assert.
        Assert.False(hasKey);
    }

    [Theory]
    [InlineData("AppStrings.resx")]
    [InlineData("AppStrings.en.resx")]
    public void ResourceFile_ShareSwitchKeys_Exist(string resxFileName)
    {
        // Arrange.
        var keys = LoadValues(resxFileName).Keys.ToHashSet();
        string[] expectedKeys =
        [
            "PublicDishes_PublishToggleLabel",
            "PublicDishes_DuplicateButton",
        ];

        // Act.
        var missingKeys = expectedKeys.Where(x => !keys.Contains(x)).ToList();

        // Assert.
        Assert.Empty(missingKeys);
    }

    [Theory]
    [InlineData("AppStrings.resx")]
    [InlineData("AppStrings.en.resx")]
    public void ResourceFile_RowButtonLabelKeys_AreRemoved(string resxFileName)
    {
        // Arrange.
        var keys = LoadValues(resxFileName).Keys.ToHashSet();
        string[] removedKeys =
        [
            "PublicDishes_Publish",
            "PublicDishes_Unpublish",
            "PublicDishes_ShareConfirmTitle",
            "PublicDishes_ShareConfirmMessage",
            "PublicDishes_ShareConfirmButton",
            "PublicDishes_ShareConfirmCancel",
            "PublicDishes_ShareHelp",
            "PublicDishes_PageIntro",
            "DishDetails_MoreActionsCompareHint",
            "DishCompare_TakeOverNote",
        ];

        // Act.
        var remainingKeys = removedKeys.Where(x => keys.Contains(x)).ToList();

        // Assert.
        Assert.Empty(remainingKeys);
    }

    [Theory]
    [InlineData("AppStrings.resx")]
    [InlineData("AppStrings.en.resx")]
    public void ResourceFile_CompareAndPageExplanationKeys_Exist(string resxFileName)
    {
        // Arrange.
        var keys = LoadValues(resxFileName).Keys.ToHashSet();
        string[] expectedKeys =
        [
            "DishCompare_Intro",
            "DishCompare_NotInTheirVersion",
            "DishCompare_Add",
            "DishCompare_AddAria",
            "DishCompare_Remove",
            "DishCompare_RemoveAria",
            "DishCompare_TakeOverAria",
            "DishCompare_TakeOverOrder",
            "DishCompare_TakeOverOrderAria",
            "DishCompare_SaveAsNew",
            "DishCompare_LegendMine",
            "DishCompare_LegendTheirs",
            "DishCompare_NowIdentical",
            "DishCompare_TakeOverSaved",
            "DishCompare_WholeVersionLabel",
            "PublicDishes_ShareNote",
        ];

        // Act.
        var missingKeys = expectedKeys.Where(x => !keys.Contains(x)).ToList();

        // Assert.
        Assert.Empty(missingKeys);
    }

    [Theory]
    [InlineData("AppStrings.resx")]
    [InlineData("AppStrings.en.resx")]
    public void ResourceFile_CompareCloseKey_IsRemoved(string resxFileName)
    {
        // Arrange.
        var keys = LoadValues(resxFileName).Keys.ToHashSet();

        // Act.
        var hasCloseKey = keys.Contains("DishCompare_Close");

        // Assert.
        Assert.False(hasCloseKey);
    }

    private static HashSet<string> LoadPublicDishKeys(string resxFileName)
    {
        return LoadValues(resxFileName).Keys
            .Where(x => PublicDishPrefixes.Any(prefix => x.StartsWith(prefix, StringComparison.Ordinal)))
            .ToHashSet();
    }

    private static Dictionary<string, string> LoadValues(string resxFileName)
    {
        var fullPath = Path.Combine(ResourcesPath, resxFileName);
        return XDocument.Load(fullPath)
            .Descendants("data")
            .Where(x => x.Attribute("name") != null)
            .ToDictionary(x => x.Attribute("name")!.Value, x => x.Element("value")?.Value ?? string.Empty);
    }
}
