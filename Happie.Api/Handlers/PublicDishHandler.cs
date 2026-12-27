using Happie.Api.Domain;
using Happie.Api.Infrastructure.Repositories;
using Happie.Api.Results;
using Happie.Api.Services;

namespace Happie.Api.Handlers;

/// <summary>Handles reading and copying the public dishes of other households.</summary>
public class PublicDishHandler : IPublicDishHandler
{
    private readonly IPublicDishFamilyRepository _familyRepository;
    private readonly IPublicDishVariantRepository _variantRepository;
    private readonly ISavedDishRepository _savedDishRepository;
    private readonly IRecipeSummaryRepository _recipeSummaryRepository;
    private readonly IIngredientRepository _ingredientRepository;
    private readonly ICookingInstructionRepository _cookingInstructionRepository;
    private readonly IDishContentLoader _contentLoader;
    private readonly ISavedDishRecordConverter _savedDishRecordConverter;
    private readonly IPublicDishIndexUpdater _publicDishIndexUpdater;

    /// <summary>Initializes a new instance of <see cref="PublicDishHandler"/>.</summary>
    public PublicDishHandler(
        IPublicDishFamilyRepository familyRepository,
        IPublicDishVariantRepository variantRepository,
        ISavedDishRepository savedDishRepository,
        IRecipeSummaryRepository recipeSummaryRepository,
        IIngredientRepository ingredientRepository,
        ICookingInstructionRepository cookingInstructionRepository,
        IDishContentLoader contentLoader,
        ISavedDishRecordConverter savedDishRecordConverter,
        IPublicDishIndexUpdater publicDishIndexUpdater)
    {
        _familyRepository = familyRepository;
        _variantRepository = variantRepository;
        _savedDishRepository = savedDishRepository;
        _recipeSummaryRepository = recipeSummaryRepository;
        _ingredientRepository = ingredientRepository;
        _cookingInstructionRepository = cookingInstructionRepository;
        _contentLoader = contentLoader;
        _savedDishRecordConverter = savedDishRecordConverter;
        _publicDishIndexUpdater = publicDishIndexUpdater;
    }

    /// <inheritdoc/>
    public async Task<PublicDishPageResult> GetPublicDishesAsync(Guid householdId, string? search, int pageSize, string? pageToken, CancellationToken cancellationToken = default)
    {
        var families = await _familyRepository.GetAllAsync(cancellationToken);
        var ownDishes = await _savedDishRepository.GetAllAsync(householdId, cancellationToken);

        // Only families without an active dish of the household are listed.
        var ownFamilyIds = ownDishes
            .Where(x => !x.IsDeleted && x.DishFamilyId is not null)
            .Select(x => x.DishFamilyId!.Value)
            .ToHashSet();
        var missing = families
            .Where(x => !ownFamilyIds.Contains(x.FamilyId));

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            missing = missing.Where(x => x.Description.Contains(term, StringComparison.OrdinalIgnoreCase));
        }

        var ordered = missing
            .OrderByDescending(x => x.HouseholdCount)
            .ThenByDescending(x => x.LastChangedAt)
            .ThenBy(x => x.FamilyId)
            .ToList();

        var size = Math.Max(1, pageSize);
        var offset = ParseOffset(pageToken);
        var items = ordered.Skip(offset).Take(size).ToList();
        var nextOffset = offset + items.Count;
        var nextToken = nextOffset < ordered.Count ? EncodeOffset(nextOffset) : null;

        return new PublicDishPageResult(items, nextToken);
    }

    /// <inheritdoc/>
    public async Task<PublicDishVariantsResult?> GetVariantsAsync(Guid householdId, Guid familyId, CancellationToken cancellationToken = default)
    {
        var rows = await _variantRepository.GetByFamilyAsync(familyId, cancellationToken);
        var otherRows = rows
            .Where(x => x.HouseholdId != householdId)
            .ToList();

        var groups = VariantGrouper.Group(otherRows);
        if (groups.Count == 0)
            return null;

        // A group whose source changed or disappeared since the index was written is left out.
        var loadedEntries = await VariantGroupSupport.LoadGroupEntriesAsync(_contentLoader, otherRows, groups, cancellationToken);
        if (loadedEntries.Count == 0)
            return null;

        var ownDishes = await _savedDishRepository.GetAllAsync(householdId, cancellationToken);
        var hasOwnVersion = ownDishes.Any(x => !x.IsDeleted && x.DishFamilyId == familyId);

        return new PublicDishVariantsResult(familyId, hasOwnVersion, loadedEntries);
    }

    /// <inheritdoc/>
    public async Task<PublicDishCopyResult> CopyAsync(Guid householdId, Guid familyId, string contentHash, string? description, CancellationToken cancellationToken = default)
    {
        // Step 1: validate the optional replacement description.
        string? replacement = null;
        if (description is not null)
        {
            replacement = description.Trim();
            if (replacement.Length == 0 || replacement.Length > 100 || replacement.Contains('&'))
                return new PublicDishCopyResult(PublicDishCopyOutcome.ValidationError);
        }

        // Steps 2 and 3: pick the row with the requested hash from other households, load it again, and verify that it is still visible and unchanged.
        var resolved = await VariantGroupSupport.ResolveSourceAsync(
            _variantRepository,
            _savedDishRepository,
            _contentLoader,
            householdId,
            familyId,
            contentHash,
            cancellationToken);
        if (resolved is null)
            return new PublicDishCopyResult(PublicDishCopyOutcome.NotFound);

        var source = resolved.Row;
        var content = resolved.Content;

        // Step 4: the resulting description must not match any dish of the household, active or deleted.
        var newDescription = replacement ?? content.Description;
        var allDishes = await _savedDishRepository.GetAllAsync(householdId, cancellationToken);
        if (allDishes.Any(x => string.Equals(x.Description, newDescription, StringComparison.OrdinalIgnoreCase)))
            return new PublicDishCopyResult(PublicDishCopyOutcome.AlreadyExists);

        // Step 5: write the recipe rows with new IDs first and the dish row last.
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
            newDescription,
            false,
            HasContent: DishContentWriter.HasContent(content),
            IsPublic: true,
            DishFamilyId: familyId,
            CopiedFromDishId: source.SavedDishId,
            DishFamilyJoinedAt: DateTimeOffset.UtcNow);
        await _savedDishRepository.UpsertAsync(newDish, cancellationToken);

        // Step 6: convert matching dish records, then refresh the index.
        var dishesWithNew = allDishes.Append(newDish).ToList();
        await _savedDishRecordConverter.ConvertMatchingDishRecordsAsync(householdId, newDish, dishesWithNew, cancellationToken);
        await _publicDishIndexUpdater.RefreshVariantAsync(householdId, newDishId, cancellationToken);

        return new PublicDishCopyResult(PublicDishCopyOutcome.Created, newDish);
    }

    // Encodes an offset as base64url text.
    private static string EncodeOffset(int offset)
    {
        var bytes = System.Text.Encoding.UTF8.GetBytes(offset.ToString(System.Globalization.CultureInfo.InvariantCulture));
        return Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }

    // Decodes a page token to an offset. A missing or invalid token gives 0.
    private static int ParseOffset(string? pageToken)
    {
        if (string.IsNullOrEmpty(pageToken))
            return 0;

        try
        {
            var base64 = pageToken.Replace('-', '+').Replace('_', '/');
            base64 = base64.PadRight(base64.Length + (4 - base64.Length % 4) % 4, '=');
            var text = System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(base64));
            return int.TryParse(text, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var offset) ? offset : 0;
        }
        catch (FormatException)
        {
            return 0;
        }
    }
}
