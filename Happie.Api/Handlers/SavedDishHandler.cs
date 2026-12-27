using Happie.Api.Domain;
using Happie.Api.Infrastructure.Repositories;
using Happie.Api.Results;
using Happie.Api.Services;

namespace Happie.Api.Handlers;

/// <summary>Handles saved dish management operations.</summary>
public class SavedDishHandler : ISavedDishHandler
{
    private readonly ISavedDishRepository _savedDishRepository;
    private readonly IDishRepository _dishRepository;
    private readonly IDayPlanDishLinkRepository _dayPlanDishLinkRepository;
    private readonly IRecipeSummaryRepository _recipeSummaryRepository;
    private readonly IIngredientRepository _ingredientRepository;
    private readonly ICookingInstructionRepository _cookingInstructionRepository;
    private readonly ISavedDishRecordConverter _savedDishRecordConverter;
    private readonly IPublicDishIndexUpdater _publicDishIndexUpdater;
    private readonly IDishContentLoader _contentLoader;
    private readonly IIngredientCheckRepository _ingredientCheckRepository;
    private readonly IPublicDishVariantRepository _publicDishVariantRepository;

    /// <summary>Initializes a new instance of <see cref="SavedDishHandler"/>.</summary>
    public SavedDishHandler(
        ISavedDishRepository savedDishRepository,
        IDishRepository dishRepository,
        IDayPlanDishLinkRepository dayPlanDishLinkRepository,
        IRecipeSummaryRepository recipeSummaryRepository,
        IIngredientRepository ingredientRepository,
        ICookingInstructionRepository cookingInstructionRepository,
        ISavedDishRecordConverter savedDishRecordConverter,
        IPublicDishIndexUpdater publicDishIndexUpdater,
        IDishContentLoader contentLoader,
        IIngredientCheckRepository ingredientCheckRepository,
        IPublicDishVariantRepository publicDishVariantRepository)
    {
        _ingredientCheckRepository = ingredientCheckRepository;
        _publicDishVariantRepository = publicDishVariantRepository;
        _contentLoader = contentLoader;
        _publicDishIndexUpdater = publicDishIndexUpdater;
        _savedDishRepository = savedDishRepository;
        _dishRepository = dishRepository;
        _dayPlanDishLinkRepository = dayPlanDishLinkRepository;
        _recipeSummaryRepository = recipeSummaryRepository;
        _ingredientRepository = ingredientRepository;
        _cookingInstructionRepository = cookingInstructionRepository;
        _savedDishRecordConverter = savedDishRecordConverter;
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<SavedDish>> GetAllActiveAsync(Guid householdId, CancellationToken cancellationToken = default)
    {
        var allDishes = await _savedDishRepository.GetAllAsync(householdId, cancellationToken);

        var activeDishes = allDishes
            .Where(x => !x.IsDeleted)
            .OrderBy(x => x.Description, StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (activeDishes.Count == 0)
            return activeDishes;

        // Query all recipe content for the household in three partition queries.
        var summaries = await _recipeSummaryRepository.GetAllByHouseholdAsync(householdId, cancellationToken);
        var ingredients = await _ingredientRepository.GetAllByHouseholdAsync(householdId, cancellationToken);
        var instructions = await _cookingInstructionRepository.GetAllByHouseholdAsync(householdId, cancellationToken);

        // Build a set of saved dish IDs that have any recipe content.
        var dishesWithContent = new HashSet<Guid>();

        // A summary row may persist with all-null fields, so check for at least one non-null value.
        foreach (var summary in summaries)
        {
            if (!string.IsNullOrWhiteSpace(summary.Summary) || summary.CookingDurationMinutes is not null || summary.Servings is not null)
                dishesWithContent.Add(summary.SavedDishId);
        }

        foreach (var ingredient in ingredients)
            dishesWithContent.Add(ingredient.SavedDishId);

        foreach (var instruction in instructions)
            dishesWithContent.Add(instruction.SavedDishId);

        var differingDishIds = await GetDishIdsWithDifferingVariantsAsync(
            householdId,
            activeDishes,
            summaries,
            ingredients,
            instructions,
            cancellationToken);

        return activeDishes
            .Select(x => x with
            {
                HasContent = dishesWithContent.Contains(x.Id),
                HasDifferingVariants = differingDishIds.Contains(x.Id),
            })
            .ToList();
    }

    /// <inheritdoc/>
    public async Task<SavedDishOwnVariantsResult?> GetOwnVariantsAsync(Guid householdId, Guid savedDishId, CancellationToken cancellationToken = default)
    {
        var dish = await _savedDishRepository.GetAsync(householdId, savedDishId, cancellationToken);
        if (dish?.DishFamilyId is not { } familyId)
            return null;

        var ownContent = await _contentLoader.LoadAsync(householdId, savedDishId, cancellationToken);
        if (ownContent is null)
            return null;

        var ownHash = DishContentHasher.Compute(ownContent);

        var rows = await _publicDishVariantRepository.GetByFamilyAsync(familyId, cancellationToken);
        var otherRows = rows
            .Where(x => x.HouseholdId != householdId)
            .ToList();

        var groups = VariantGrouper.Group(otherRows);
        var entries = await VariantGroupSupport.LoadGroupEntriesAsync(_contentLoader, otherRows, groups, cancellationToken);

        var ownEntries = entries
            .Select(x => new SavedDishOwnVariantGroupEntry(x.Group, x.Content, x.Group.ContentHash != ownHash))
            .ToList();

        return new SavedDishOwnVariantsResult(familyId, ownEntries);
    }

    /// <inheritdoc/>
    public async Task<SavedDishReplaceResult> ReplaceContentAsync(Guid householdId, Guid savedDishId, Guid familyId, string contentHash, CancellationToken cancellationToken = default)
    {
        var target = await _savedDishRepository.GetAsync(householdId, savedDishId, cancellationToken);
        if (target is null || target.IsDeleted)
            return new SavedDishReplaceResult(SavedDishReplaceOutcome.NotFound);

        var resolved = await VariantGroupSupport.ResolveSourceAsync(
            _publicDishVariantRepository,
            _savedDishRepository,
            _contentLoader,
            householdId,
            familyId,
            contentHash,
            cancellationToken);
        if (resolved is null)
            return new SavedDishReplaceResult(SavedDishReplaceOutcome.NotFound);

        var content = resolved.Content;

        // The description must not match another dish of the household, active or deleted. Nothing is written before this check.
        var allDishes = await _savedDishRepository.GetAllAsync(householdId, cancellationToken);
        if (allDishes.Any(x => x.Id != savedDishId && string.Equals(x.Description, content.Description, StringComparison.OrdinalIgnoreCase)))
            return new SavedDishReplaceResult(SavedDishReplaceOutcome.AlreadyExists);

        var updated = target with { Description = content.Description, HasContent = DishContentWriter.HasContent(content) };
        await _savedDishRepository.UpsertAsync(updated, cancellationToken);

        // Replace the summary.
        var hasSummary = !string.IsNullOrWhiteSpace(content.Summary) || content.CookingDurationMinutes is not null || content.Servings is not null;
        if (!hasSummary)
            await _recipeSummaryRepository.DeleteAsync(householdId, savedDishId, cancellationToken);

        // Replace the ingredients and their checks, and the instructions, by deleting the old rows and inserting new ones with new IDs.
        var oldIngredients = await _ingredientRepository.GetAllAsync(householdId, savedDishId, cancellationToken);
        if (oldIngredients.Count > 0)
        {
            var ingredientKeys = oldIngredients
                .Select(x => (x.SavedDishId, x.Id))
                .ToList();
            await _ingredientRepository.BatchDeleteAsync(householdId, ingredientKeys, cancellationToken);
            await _ingredientCheckRepository.BatchDeleteAsync(householdId, ingredientKeys, cancellationToken);
        }

        var oldInstructions = await _cookingInstructionRepository.GetAllAsync(householdId, savedDishId, cancellationToken);
        if (oldInstructions.Count > 0)
        {
            var instructionKeys = oldInstructions
                .Select(x => (x.SavedDishId, x.Id))
                .ToList();
            await _cookingInstructionRepository.BatchDeleteAsync(householdId, instructionKeys, cancellationToken);
        }

        await DishContentWriter.WriteRecipeRowsAsync(
            _recipeSummaryRepository,
            _ingredientRepository,
            _cookingInstructionRepository,
            householdId,
            savedDishId,
            content,
            cancellationToken);

        await _publicDishIndexUpdater.RefreshVariantAsync(householdId, savedDishId, cancellationToken);

        return new SavedDishReplaceResult(SavedDishReplaceOutcome.Replaced, updated);
    }

    /// <inheritdoc/>
    public async Task<SavedDishCreateResult> CreateAsync(Guid householdId, string description, CancellationToken cancellationToken = default)
    {
        var trimmed = description.Trim();

        if (trimmed.Length == 0 || trimmed.Length > 100 || trimmed.Contains('&'))
            return new SavedDishCreateResult(SavedDishCreateOutcome.ValidationError);

        var allDishes = await _savedDishRepository.GetAllAsync(householdId, cancellationToken);

        // Check for an existing match (case-insensitive).
        var existingMatch = allDishes.FirstOrDefault(x =>
            string.Equals(x.Description, trimmed, StringComparison.OrdinalIgnoreCase));

        if (existingMatch is not null)
        {
            if (!existingMatch.IsDeleted)
                return new SavedDishCreateResult(SavedDishCreateOutcome.AlreadyExists);

            // Reactivate soft-deleted match.
            var reactivated = existingMatch with { IsDeleted = false, Description = trimmed };
            await _savedDishRepository.UpsertAsync(reactivated, cancellationToken);

            // Build the full dish list including the reactivated dish for multi-part matching.
            var dishesWithReactivated = allDishes
                .Select(x => x.Id == reactivated.Id ? reactivated : x)
                .ToList();
            await _savedDishRecordConverter.ConvertMatchingDishRecordsAsync(householdId, reactivated, dishesWithReactivated, cancellationToken);
            await _publicDishIndexUpdater.RefreshVariantAsync(householdId, reactivated.Id, cancellationToken);
            return new SavedDishCreateResult(SavedDishCreateOutcome.Reactivated, reactivated);
        }

        // Create new saved dish.
        var newDish = new SavedDish(Guid.NewGuid(), householdId, trimmed, false);
        await _savedDishRepository.UpsertAsync(newDish, cancellationToken);

        // Build the full dish list including the newly created dish for multi-part matching.
        var dishesWithNew = allDishes.Append(newDish).ToList();
        await _savedDishRecordConverter.ConvertMatchingDishRecordsAsync(householdId, newDish, dishesWithNew, cancellationToken);
        await _publicDishIndexUpdater.RefreshVariantAsync(householdId, newDish.Id, cancellationToken);
        return new SavedDishCreateResult(SavedDishCreateOutcome.Created, newDish);
    }

    /// <inheritdoc/>
    public async Task<SavedDishUpdateResult> UpdateAsync(Guid householdId, Guid savedDishId, string description, CancellationToken cancellationToken = default)
    {
        var trimmed = description.Trim();

        if (trimmed.Length == 0 || trimmed.Length > 100 || trimmed.Contains('&'))
            return new SavedDishUpdateResult(SavedDishUpdateOutcome.ValidationError);

        var target = await _savedDishRepository.GetAsync(householdId, savedDishId, cancellationToken);

        if (target is null || target.IsDeleted)
            return new SavedDishUpdateResult(SavedDishUpdateOutcome.NotFound);

        // Check uniqueness excluding self (case-insensitive).
        var allDishes = await _savedDishRepository.GetAllAsync(householdId, cancellationToken);
        var conflict = allDishes.FirstOrDefault(x =>
            x.Id != savedDishId &&
            string.Equals(x.Description, trimmed, StringComparison.OrdinalIgnoreCase));

        if (conflict is not null)
            return new SavedDishUpdateResult(SavedDishUpdateOutcome.AlreadyExists);

        var updated = target with { Description = trimmed };
        await _savedDishRepository.UpsertAsync(updated, cancellationToken);
        await _publicDishIndexUpdater.RefreshVariantAsync(householdId, savedDishId, cancellationToken);
        return new SavedDishUpdateResult(SavedDishUpdateOutcome.Updated, updated);
    }

    /// <inheritdoc/>
    public async Task<SavedDishDeleteResult> DeleteAsync(Guid householdId, Guid savedDishId, CancellationToken cancellationToken = default)
    {
        var target = await _savedDishRepository.GetAsync(householdId, savedDishId, cancellationToken);

        if (target is null || target.IsDeleted)
            return SavedDishDeleteResult.NotFound;

        var softDeleted = target with { IsDeleted = true };
        await _savedDishRepository.UpsertAsync(softDeleted, cancellationToken);
        await _publicDishIndexUpdater.RefreshVariantAsync(householdId, savedDishId, cancellationToken);
        return SavedDishDeleteResult.Deleted;
    }

    /// <inheritdoc/>
    public async Task<SavedDishPublishResult> SetPublicAsync(Guid householdId, Guid savedDishId, bool isPublic, CancellationToken cancellationToken = default)
    {
        var target = await _savedDishRepository.GetAsync(householdId, savedDishId, cancellationToken);

        if (target is null)
            return new SavedDishPublishResult(SavedDishPublishOutcome.NotFound);

        // A deleted dish can be unpublished but never published.
        if (target.IsDeleted && isPublic)
            return new SavedDishPublishResult(SavedDishPublishOutcome.ValidationError);

        var updated = target with { IsPublic = isPublic };

        // Publishing a dish without a family starts one. Unpublishing never clears the family.
        if (isPublic && updated.DishFamilyId is null)
            updated = updated with { DishFamilyId = Guid.NewGuid(), DishFamilyJoinedAt = DateTimeOffset.UtcNow };

        await _savedDishRepository.UpsertAsync(updated, cancellationToken);
        await _publicDishIndexUpdater.RefreshVariantAsync(householdId, savedDishId, cancellationToken);
        return new SavedDishPublishResult(SavedDishPublishOutcome.Updated, updated);
    }

    /// <inheritdoc/>
    public async Task<SavedDishDuplicateResult> DuplicateAsync(Guid householdId, Guid sourceId, string description, CancellationToken cancellationToken = default)
    {
        var trimmed = description.Trim();

        if (trimmed.Length == 0 || trimmed.Length > 100 || trimmed.Contains('&'))
            return new SavedDishDuplicateResult(SavedDishDuplicateOutcome.ValidationError);

        var source = await _savedDishRepository.GetAsync(householdId, sourceId, cancellationToken);
        if (source is null || source.IsDeleted)
            return new SavedDishDuplicateResult(SavedDishDuplicateOutcome.NotFound);

        // Any dish of the household, active or deleted, blocks the description (case-insensitive).
        var allDishes = await _savedDishRepository.GetAllAsync(householdId, cancellationToken);
        if (allDishes.Any(x => string.Equals(x.Description, trimmed, StringComparison.OrdinalIgnoreCase)))
            return new SavedDishDuplicateResult(SavedDishDuplicateOutcome.AlreadyExists);

        var content = await _contentLoader.LoadAsync(householdId, sourceId, cancellationToken);
        if (content is null)
            return new SavedDishDuplicateResult(SavedDishDuplicateOutcome.NotFound);

        var now = DateTimeOffset.UtcNow;

        // A source without a family starts one.
        var familyId = source.DishFamilyId ?? Guid.NewGuid();
        if (source.DishFamilyId is null)
        {
            source = source with { DishFamilyId = familyId, DishFamilyJoinedAt = now };
            await _savedDishRepository.UpsertAsync(source, cancellationToken);
        }

        // Write the recipe rows first and the dish row last.
        var newDishId = Guid.NewGuid();
        await DishContentWriter.WriteRecipeRowsAsync(
            _recipeSummaryRepository,
            _ingredientRepository,
            _cookingInstructionRepository,
            householdId,
            newDishId,
            content,
            cancellationToken);

        var newDish = new SavedDish(
            newDishId,
            householdId,
            trimmed,
            false,
            HasContent: DishContentWriter.HasContent(content),
            IsPublic: false,
            DishFamilyId: familyId,
            CopiedFromDishId: sourceId,
            DishFamilyJoinedAt: now);
        await _savedDishRepository.UpsertAsync(newDish, cancellationToken);

        var dishesWithNew = allDishes
            .Select(x => x.Id == source.Id ? source : x)
            .Append(newDish)
            .ToList();
        await _savedDishRecordConverter.ConvertMatchingDishRecordsAsync(householdId, newDish, dishesWithNew, cancellationToken);
        await _publicDishIndexUpdater.RefreshVariantAsync(householdId, sourceId, cancellationToken);
        await _publicDishIndexUpdater.RefreshVariantAsync(householdId, newDishId, cancellationToken);

        return new SavedDishDuplicateResult(SavedDishDuplicateOutcome.Created, newDish);
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<string>> GetSuggestionsAsync(Guid householdId, CancellationToken cancellationToken = default)
    {
        var dishRecords = await _dishRepository.GetAllByPartitionAsync(householdId, cancellationToken);
        var allSavedDishes = await _savedDishRepository.GetAllAsync(householdId, cancellationToken);

        // Build a set of all saved dish descriptions (active + soft-deleted) for exclusion.
        var savedDescriptions = allSavedDishes
            .Select(x => x.Description.Trim())
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        // Determine which dates already have links (those are already linked to saved dishes).
        var existingLinks = await _dayPlanDishLinkRepository.GetAllByHouseholdAsync(householdId, cancellationToken);
        var datesWithLinks = existingLinks.Select(x => x.Date).ToHashSet();

        // Filter DishRecords: non-empty description, not matching any saved dish, no existing links.
        var candidates = dishRecords
            .Where(x => !string.IsNullOrWhiteSpace(x.Description) &&
                        !savedDescriptions.Contains(x.Description.Trim()) &&
                        !datesWithLinks.Contains(x.Date))
            .OrderByDescending(x => x.Date)
            .ToList();

        // Take distinct descriptions (case-insensitive), limit to 5.
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var suggestions = new List<string>();

        foreach (var record in candidates)
        {
            var trimmed = record.Description.Trim();
            if (seen.Add(trimmed))
            {
                suggestions.Add(trimmed);
                if (suggestions.Count >= 5)
                    break;
            }
        }

        return suggestions;
    }

    // Returns the IDs of the dishes whose family has a variant of another household with a different content hash.
    private async Task<HashSet<Guid>> GetDishIdsWithDifferingVariantsAsync(
        Guid householdId,
        IReadOnlyList<SavedDish> activeDishes,
        IReadOnlyList<RecipeSummary> summaries,
        IReadOnlyList<Ingredient> ingredients,
        IReadOnlyList<CookingInstruction> instructions,
        CancellationToken cancellationToken)
    {
        var familyDishes = activeDishes
            .Where(x => x.DishFamilyId is not null)
            .ToList();
        if (familyDishes.Count == 0)
            return new HashSet<Guid>();

        // Compute the own hash of every dish with a family from the recipe content that is already loaded.
        var summaryByDish = summaries.ToDictionary(x => x.SavedDishId);
        var ingredientsByDish = ingredients.ToLookup(x => x.SavedDishId);
        var instructionsByDish = instructions.ToLookup(x => x.SavedDishId);
        var ownHashes = familyDishes.ToDictionary(
            x => x.Id,
            x => DishContentHasher.Compute(CreateContent(x, summaryByDish.GetValueOrDefault(x.Id), ingredientsByDish[x.Id], instructionsByDish[x.Id])));

        // Read one variants partition per distinct family, at most 8 at once.
        var familyIds = familyDishes
            .Select(x => x.DishFamilyId!.Value)
            .Distinct()
            .ToList();
        using var throttle = new SemaphoreSlim(8);
        var readTasks = familyIds
            .Select(async familyId =>
            {
                await throttle.WaitAsync(cancellationToken);
                try
                {
                    return (familyId, rows: await _publicDishVariantRepository.GetByFamilyAsync(familyId, cancellationToken));
                }
                finally
                {
                    throttle.Release();
                }
            })
            .ToList();
        var familyRows = (await Task.WhenAll(readTasks)).ToDictionary(x => x.familyId, x => x.rows);

        return familyDishes
            .Where(x => familyRows[x.DishFamilyId!.Value].Any(row => row.HouseholdId != householdId && row.ContentHash != ownHashes[x.Id]))
            .Select(x => x.Id)
            .ToHashSet();
    }

    // Builds the content of a dish from rows that are already loaded.
    private static DishContent CreateContent(
        SavedDish dish,
        RecipeSummary? summary,
        IEnumerable<Ingredient> ingredients,
        IEnumerable<CookingInstruction> instructions)
    {
        return new DishContent(
            dish.Description,
            summary?.Summary,
            summary?.CookingDurationMinutes,
            summary?.Servings,
            ingredients
                .OrderBy(x => x.SortOrder)
                .Select(x => new DishContentIngredient(x.Amount, x.Unit, x.Name))
                .ToList(),
            instructions
                .OrderBy(x => x.SortOrder)
                .Select(x => x.Text)
                .ToList());
    }
}
