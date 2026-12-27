using Happie.Api.Domain;
using Happie.Api.Infrastructure.Repositories;

namespace Happie.Api.Services;

/// <summary>Loads the content of a saved dish with single-partition reads of one household.</summary>
public class DishContentLoader : IDishContentLoader
{
    private readonly ISavedDishRepository _savedDishRepository;
    private readonly IRecipeSummaryRepository _recipeSummaryRepository;
    private readonly IIngredientRepository _ingredientRepository;
    private readonly ICookingInstructionRepository _cookingInstructionRepository;

    /// <summary>Initializes a new instance of <see cref="DishContentLoader"/>.</summary>
    public DishContentLoader(
        ISavedDishRepository savedDishRepository,
        IRecipeSummaryRepository recipeSummaryRepository,
        IIngredientRepository ingredientRepository,
        ICookingInstructionRepository cookingInstructionRepository)
    {
        _savedDishRepository = savedDishRepository;
        _recipeSummaryRepository = recipeSummaryRepository;
        _ingredientRepository = ingredientRepository;
        _cookingInstructionRepository = cookingInstructionRepository;
    }

    /// <inheritdoc/>
    public async Task<DishContent?> LoadAsync(Guid householdId, Guid savedDishId, CancellationToken cancellationToken = default)
    {
        var dish = await _savedDishRepository.GetAsync(householdId, savedDishId, cancellationToken);
        if (dish is null)
            return null;

        var summaryTask = _recipeSummaryRepository.GetAsync(householdId, savedDishId, cancellationToken);
        var ingredientsTask = _ingredientRepository.GetAllAsync(householdId, savedDishId, cancellationToken);
        var instructionsTask = _cookingInstructionRepository.GetAllAsync(householdId, savedDishId, cancellationToken);
        await Task.WhenAll(summaryTask, ingredientsTask, instructionsTask);

        var summary = summaryTask.Result;
        var ingredients = ingredientsTask.Result
            .OrderBy(x => x.SortOrder)
            .Select(x => new DishContentIngredient(x.Amount, x.Unit, x.Name))
            .ToList();
        var instructions = instructionsTask.Result
            .OrderBy(x => x.SortOrder)
            .Select(x => x.Text)
            .ToList();

        return new DishContent(
            dish.Description,
            summary?.Summary,
            summary?.CookingDurationMinutes,
            summary?.Servings,
            ingredients,
            instructions);
    }
}
