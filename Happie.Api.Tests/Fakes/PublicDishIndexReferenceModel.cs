using Happie.Api.Domain;
using Happie.Api.Handlers;
using Happie.Api.Services;

namespace Happie.Api.Tests.Fakes;

/// <summary>Reference model that rebuilds the expected public dish index from the source tables.</summary>
public static class PublicDishIndexReferenceModel
{
    /// <summary>
    /// Rebuilds the expected index. A variant row exists for each dish with a family that is public and not deleted.
    /// A family row exists only when it has variants, with the distinct household count, the description of the first group,
    /// and the latest change time.
    /// </summary>
    /// <param name="savedDishes">Every saved dish of every household.</param>
    /// <param name="contentLoader">Loads the content of one dish from the source tables.</param>
    /// <param name="changedAtLookup">
    /// Returns the change time of a variant. The change time depends on the clock and cannot be derived from the source,
    /// so tests pass the stored value, or leave it out to get <see cref="DateTimeOffset.MinValue"/>.
    /// </param>
    /// <param name="cancellationToken">Cancellation token.</param>
    public static async Task<PublicDishIndexSnapshot> RebuildAsync(
        IReadOnlyList<SavedDish> savedDishes,
        IDishContentLoader contentLoader,
        Func<Guid, Guid, Guid, DateTimeOffset>? changedAtLookup = null,
        CancellationToken cancellationToken = default)
    {
        var variants = new List<PublicDishVariant>();
        foreach (var dish in savedDishes.Where(x => x is { IsPublic: true, IsDeleted: false, DishFamilyId: not null }))
        {
            var content = await contentLoader.LoadAsync(dish.HouseholdId, dish.Id, cancellationToken)
                ?? throw new InvalidOperationException("A stored saved dish must have loadable content.");
            var familyId = dish.DishFamilyId!.Value;
            variants.Add(new PublicDishVariant(
                familyId,
                dish.HouseholdId,
                dish.Id,
                dish.Description,
                DishContentHasher.Compute(content),
                changedAtLookup?.Invoke(familyId, dish.HouseholdId, dish.Id) ?? DateTimeOffset.MinValue,
                dish.DishFamilyJoinedAt ?? DateTimeOffset.MinValue));
        }

        var families = variants
            .GroupBy(x => x.FamilyId)
            .Select(x => new PublicDishFamily(
                x.Key,
                VariantGrouper.Group(x.ToList())[0].Description,
                x.Select(y => y.HouseholdId).Distinct().Count(),
                x.Max(y => y.ChangedAt)))
            .ToList();

        return new PublicDishIndexSnapshot(variants, families);
    }
}
