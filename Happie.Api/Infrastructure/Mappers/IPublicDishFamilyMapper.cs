using Happie.Api.Domain;
using Happie.Api.Infrastructure.Entities;

namespace Happie.Api.Infrastructure.Mappers;

/// <summary>Maps between <see cref="PublicDishFamilyEntity"/> and <see cref="PublicDishFamily"/>.</summary>
public interface IPublicDishFamilyMapper
{
    /// <summary>Converts an entity to a domain object.</summary>
    PublicDishFamily ToModel(PublicDishFamilyEntity entity);

    /// <summary>Converts a domain object to an entity.</summary>
    PublicDishFamilyEntity ToEntity(PublicDishFamily family);
}
