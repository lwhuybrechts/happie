namespace Happie.Api.Domain;

/// <summary>A reusable dish description saved at the household level.</summary>
public record SavedDish(
    Guid Id,
    Guid HouseholdId,
    string Description,
    bool IsDeleted,
    bool HasContent = false,
    bool IsPublic = false,
    Guid? DishFamilyId = null,
    Guid? CopiedFromDishId = null,
    DateTimeOffset? DishFamilyJoinedAt = null,
    bool HasDifferingVariants = false);
