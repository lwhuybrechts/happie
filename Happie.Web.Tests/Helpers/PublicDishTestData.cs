using Happie.Shared.Contracts;
using Happie.Shared.Domain;

namespace Happie.Web.Tests.Helpers;

/// <summary>Factory methods for public dish DTOs shared by the public dishes component tests.</summary>
public static class PublicDishTestData
{
    /// <summary>Creates a public dish list entry.</summary>
    public static PublicDishEntryDto CreateEntry(string description, int householdCount = 2) =>
        new(Guid.NewGuid(), description, householdCount, DateTimeOffset.UtcNow);

    /// <summary>Creates a page of entries with an optional next page token.</summary>
    public static PublicDishPageResponse CreatePage(string? nextPageToken, params PublicDishEntryDto[] entries) =>
        new(entries, nextPageToken);

    /// <summary>Creates dish content with only a description.</summary>
    public static DishContentDto CreateContent(string description) =>
        new(description, null, null, null, [], []);

    /// <summary>Creates a variant group around the given content.</summary>
    public static DishVariantGroupDto CreateGroup(
        DishContentDto content,
        int versionIndex = 0,
        int householdCount = 3,
        bool isMostUsed = false,
        string? contentHash = null) =>
        new(contentHash ?? $"hash-{versionIndex}", householdCount, new DateTimeOffset(2025, 3, 14, 12, 0, 0, TimeSpan.Zero), versionIndex, isMostUsed, true, content);

    /// <summary>Creates a content with every part filled.</summary>
    public static DishContentDto CreateFullContent() =>
        new(
            "Lasagna",
            "Layered pasta bake",
            45,
            4,
            [new DishContentIngredientDto(500, UnitOfMeasurement.None, "Minced beef")],
            ["Boil the pasta sheets", "Bake in the oven"]);
}
