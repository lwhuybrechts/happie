using Happie.Api.Domain;

namespace Happie.Api.Infrastructure.Repositories;

/// <summary>Repository for the public dish family index.</summary>
public interface IPublicDishFamilyRepository
{
    /// <summary>Gets all family rows from the single index partition.</summary>
    Task<IReadOnlyList<PublicDishFamily>> GetAllAsync(CancellationToken cancellationToken = default);

    /// <summary>Creates or replaces a family row.</summary>
    Task UpsertAsync(PublicDishFamily family, CancellationToken cancellationToken = default);

    /// <summary>Deletes the family row. No-ops when it does not exist.</summary>
    Task DeleteAsync(Guid familyId, CancellationToken cancellationToken = default);
}
