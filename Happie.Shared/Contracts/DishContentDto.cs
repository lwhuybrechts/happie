using System.Text.Json.Serialization;

namespace Happie.Shared.Contracts;

/// <summary>The content of a dish variant: description, summary, ingredients and instructions.</summary>
public record DishContentDto(
    [property: JsonPropertyName("description")] string Description,
    [property: JsonPropertyName("summary")] string? Summary,
    [property: JsonPropertyName("cookingDurationMinutes")] int? CookingDurationMinutes,
    [property: JsonPropertyName("servings")] int? Servings,
    [property: JsonPropertyName("ingredients")] IReadOnlyList<DishContentIngredientDto> Ingredients,
    [property: JsonPropertyName("instructions")] IReadOnlyList<string> Instructions);
