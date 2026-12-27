using Happie.Api.Domain;
using Happie.Shared.Contracts;

namespace Happie.Api.Http;

/// <summary>Maps domain dish content and variant groups to contract types. The output never contains household or dish identifiers.</summary>
public static class DishVariantDtoMapper
{
    /// <summary>Maps dish content to its contract type.</summary>
    public static DishContentDto ToDto(DishContent content)
    {
        return new DishContentDto(
            content.Description,
            content.Summary,
            content.CookingDurationMinutes,
            content.Servings,
            content.Ingredients.Select(x => new DishContentIngredientDto(x.Amount, x.Unit, x.Name)).ToList(),
            content.Instructions.ToList());
    }

    /// <summary>Maps a variant group with its content to its contract type.</summary>
    public static DishVariantGroupDto ToDto(VariantGroup group, DishContent content, bool differsFromOwn)
    {
        return new DishVariantGroupDto(
            group.ContentHash,
            group.HouseholdCount,
            group.LastChangedAt,
            group.VersionIndex,
            group.IsMostUsed,
            differsFromOwn,
            ToDto(content));
    }

    /// <summary>Maps a saved dish to its contract type.</summary>
    public static SavedDishDto ToDto(SavedDish dish)
    {
        return new SavedDishDto(dish.Id, dish.Description, dish.HasContent, dish.IsPublic, dish.HasDifferingVariants);
    }
}
