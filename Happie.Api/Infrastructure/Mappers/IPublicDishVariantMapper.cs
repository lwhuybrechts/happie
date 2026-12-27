using Happie.Api.Domain;
using Happie.Api.Infrastructure.Entities;

namespace Happie.Api.Infrastructure.Mappers;

/// <summary>Maps between <see cref="PublicDishVariantEntity"/> and <see cref="PublicDishVariant"/>.</summary>
public interface IPublicDishVariantMapper
{
    /// <summary>Converts an entity to a domain object.</summary>
    PublicDishVariant ToModel(PublicDishVariantEntity entity);

    /// <summary>Converts a domain object to an entity.</summary>
    PublicDishVariantEntity ToEntity(PublicDishVariant variant);
}
