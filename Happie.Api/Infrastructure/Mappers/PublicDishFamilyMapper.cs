using Happie.Api.Domain;
using Happie.Api.Infrastructure.Entities;

namespace Happie.Api.Infrastructure.Mappers;

/// <summary>Maps between <see cref="PublicDishFamilyEntity"/> and <see cref="PublicDishFamily"/>.</summary>
public class PublicDishFamilyMapper : IPublicDishFamilyMapper
{
    /// <inheritdoc/>
    public PublicDishFamily ToModel(PublicDishFamilyEntity entity) =>
        new(Guid.Parse(entity.RowKey), entity.Description, entity.HouseholdCount, entity.LastChangedAt);

    /// <inheritdoc/>
    public PublicDishFamilyEntity ToEntity(PublicDishFamily family)
    {
        var entity = new PublicDishFamilyEntity(family.FamilyId);
        entity.Description = family.Description;
        entity.HouseholdCount = family.HouseholdCount;
        entity.LastChangedAt = family.LastChangedAt;
        return entity;
    }
}
