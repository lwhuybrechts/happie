using Happie.Api.Domain;

namespace Happie.Api.Infrastructure.Repositories;

/// <summary>Repository for the public dish variant index.</summary>
public interface IPublicDishVariantRepository
{
    /// <summary>Gets all variant rows of a family.</summary>
    Task<IReadOnlyList<PublicDishVariant>> GetByFamilyAsync(Guid familyId, CancellationToken cancellationToken = default);

    /// <summary>Gets one variant row, or null when it does not exist.</summary>
    Task<PublicDishVariant?> GetAsync(Guid familyId, Guid householdId, Guid savedDishId, CancellationToken cancellationToken = default);

    /// <summary>Creates or replaces a variant row.</summary>
    Task UpsertAsync(PublicDishVariant variant, CancellationToken cancellationToken = default);

    /// <summary>Deletes a variant row. No-ops when it does not exist.</summary>
    Task DeleteAsync(Guid familyId, Guid householdId, Guid savedDishId, CancellationToken cancellationToken = default);
}
