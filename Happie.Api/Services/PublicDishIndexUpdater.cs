using Happie.Api.Domain;
using Happie.Api.Handlers;
using Happie.Api.Infrastructure.Repositories;

namespace Happie.Api.Services;

/// <summary>Keeps the public dish index tables in sync with the saved dishes of the households.</summary>
public class PublicDishIndexUpdater : IPublicDishIndexUpdater
{
    private readonly ISavedDishRepository _savedDishRepository;
    private readonly IDishContentLoader _contentLoader;
    private readonly IPublicDishVariantRepository _variantRepository;
    private readonly IPublicDishFamilyRepository _familyRepository;

    /// <summary>Initializes a new instance of <see cref="PublicDishIndexUpdater"/>.</summary>
    public PublicDishIndexUpdater(
        ISavedDishRepository savedDishRepository,
        IDishContentLoader contentLoader,
        IPublicDishVariantRepository variantRepository,
        IPublicDishFamilyRepository familyRepository)
    {
        _savedDishRepository = savedDishRepository;
        _contentLoader = contentLoader;
        _variantRepository = variantRepository;
        _familyRepository = familyRepository;
    }

    /// <inheritdoc/>
    public async Task RefreshVariantAsync(Guid householdId, Guid savedDishId, CancellationToken cancellationToken = default)
    {
        var dish = await _savedDishRepository.GetAsync(householdId, savedDishId, cancellationToken);
        if (dish?.DishFamilyId is not { } familyId)
            return;

        var content = dish is { IsPublic: true, IsDeleted: false }
            ? await _contentLoader.LoadAsync(householdId, savedDishId, cancellationToken)
            : null;

        if (content is null)
            await _variantRepository.DeleteAsync(familyId, householdId, savedDishId, cancellationToken);
        else
        {
            var hash = DishContentHasher.Compute(content);
            var existing = await _variantRepository.GetAsync(familyId, householdId, savedDishId, cancellationToken);
            var changedAt = existing is not null && existing.ContentHash == hash
                ? existing.ChangedAt
                : DateTimeOffset.UtcNow;

            await _variantRepository.UpsertAsync(
                new PublicDishVariant(
                    familyId,
                    householdId,
                    savedDishId,
                    content.Description,
                    hash,
                    changedAt,
                    dish.DishFamilyJoinedAt ?? changedAt),
                cancellationToken);
        }

        await RecomputeFamilyAsync(familyId, cancellationToken);
    }

    private async Task RecomputeFamilyAsync(Guid familyId, CancellationToken cancellationToken)
    {
        var rows = await _variantRepository.GetByFamilyAsync(familyId, cancellationToken);
        if (rows.Count == 0)
        {
            await _familyRepository.DeleteAsync(familyId, cancellationToken);
            return;
        }

        var groups = VariantGrouper.Group(rows);
        var family = new PublicDishFamily(
            familyId,
            groups[0].Description,
            rows.Select(x => x.HouseholdId).Distinct().Count(),
            rows.Max(x => x.ChangedAt));

        await _familyRepository.UpsertAsync(family, cancellationToken);
    }
}
