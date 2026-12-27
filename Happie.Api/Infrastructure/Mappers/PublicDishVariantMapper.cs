using Happie.Api.Domain;
using Happie.Api.Infrastructure.Entities;

namespace Happie.Api.Infrastructure.Mappers;

/// <summary>Maps between <see cref="PublicDishVariantEntity"/> and <see cref="PublicDishVariant"/>.</summary>
public class PublicDishVariantMapper : IPublicDishVariantMapper
{
    /// <inheritdoc/>
    public PublicDishVariant ToModel(PublicDishVariantEntity entity)
    {
        var familyId = Guid.Parse(entity.PartitionKey);
        var separatorIndex = entity.RowKey.IndexOf('_');
        var householdId = Guid.Parse(entity.RowKey[..separatorIndex]);
        var savedDishId = Guid.Parse(entity.RowKey[(separatorIndex + 1)..]);
        return new PublicDishVariant(
            familyId,
            householdId,
            savedDishId,
            entity.Description,
            entity.ContentHash,
            entity.ChangedAt,
            entity.FamilyJoinedAt);
    }

    /// <inheritdoc/>
    public PublicDishVariantEntity ToEntity(PublicDishVariant variant)
    {
        var entity = new PublicDishVariantEntity(variant.FamilyId, variant.HouseholdId, variant.SavedDishId);
        entity.Description = variant.Description;
        entity.ContentHash = variant.ContentHash;
        entity.ChangedAt = variant.ChangedAt;
        entity.FamilyJoinedAt = variant.FamilyJoinedAt;
        return entity;
    }
}
