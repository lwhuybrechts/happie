using Happie.Api.Domain;
using Happie.Api.Infrastructure.Repositories;

namespace Happie.Api.Services;

/// <summary>Writes the recipe rows of a dish content under a new saved dish ID.</summary>
public static class DishContentWriter
{
    /// <summary>Writes the summary, ingredients, and instructions of the content with new IDs. Checks are not copied.</summary>
    public static async Task WriteRecipeRowsAsync(
        IRecipeSummaryRepository recipeSummaryRepository,
        IIngredientRepository ingredientRepository,
        ICookingInstructionRepository cookingInstructionRepository,
        Guid householdId,
        Guid savedDishId,
        DishContent content,
        CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(content.Summary) || content.CookingDurationMinutes is not null || content.Servings is not null)
        {
            var summary = new RecipeSummary(householdId, savedDishId, content.Summary, content.CookingDurationMinutes, content.Servings);
            await recipeSummaryRepository.UpsertAsync(summary, cancellationToken);
        }

        if (content.Ingredients.Count > 0)
        {
            var ingredients = content.Ingredients
                .Select((x, index) => new Ingredient(Guid.NewGuid(), householdId, savedDishId, x.Amount, x.Unit, x.Name, index))
                .ToList();
            await ingredientRepository.BatchUpsertAsync(ingredients, cancellationToken);
        }

        if (content.Instructions.Count > 0)
        {
            var instructions = content.Instructions
                .Select((x, index) => new CookingInstruction(Guid.NewGuid(), householdId, savedDishId, x, index))
                .ToList();
            await cookingInstructionRepository.BatchUpsertAsync(instructions, cancellationToken);
        }
    }

    /// <summary>Mirrors the HasContent rule of the saved dish list.</summary>
    public static bool HasContent(DishContent content)
    {
        return !string.IsNullOrWhiteSpace(content.Summary)
            || content.CookingDurationMinutes is not null
            || content.Servings is not null
            || content.Ingredients.Count > 0
            || content.Instructions.Count > 0;
    }
}
