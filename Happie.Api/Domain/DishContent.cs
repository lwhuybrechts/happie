namespace Happie.Api.Domain;

/// <summary>The content of a dish without IDs and ingredient checks, used for hashing, copying, and replacing.</summary>
public record DishContent(
    string Description,
    string? Summary,
    int? CookingDurationMinutes,
    int? Servings,
    IReadOnlyList<DishContentIngredient> Ingredients,
    IReadOnlyList<string> Instructions);
