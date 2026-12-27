using Happie.Api.Domain;
using Happie.Api.Infrastructure.Entities;
using Happie.Api.Infrastructure.Mappers;

namespace Happie.Api.Infrastructure.Repositories;

/// <summary>Repository for the public dish variant index backed by Azure Table Storage.</summary>
public class PublicDishVariantRepository : BaseRepository<PublicDishVariantEntity>, IPublicDishVariantRepository
{
    private const string TableName = "PublicDishVariants";
    private readonly IPublicDishVariantMapper _mapper;

    /// <summary>Initializes a new instance of <see cref="PublicDishVariantRepository"/>.</summary>
    public PublicDishVariantRepository(ITableStorageClient client, IPublicDishVariantMapper mapper)
        : base(client, TableName)
    {
        _mapper = mapper;
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<PublicDishVariant>> GetByFamilyAsync(Guid familyId, CancellationToken cancellationToken = default)
    {
        var entities = await QueryByPartitionAsync(familyId.ToString(), cancellationToken);
        return entities.Select(x => _mapper.ToModel(x)).ToList();
    }

    /// <inheritdoc/>
    public async Task<PublicDishVariant?> GetAsync(Guid familyId, Guid householdId, Guid savedDishId, CancellationToken cancellationToken = default)
    {
        var entity = await GetAsync(familyId.ToString(), $"{householdId}_{savedDishId}", cancellationToken);
        return entity is null ? null : _mapper.ToModel(entity);
    }

    /// <inheritdoc/>
    public Task UpsertAsync(PublicDishVariant variant, CancellationToken cancellationToken = default)
        => UpsertAsync(_mapper.ToEntity(variant), cancellationToken);

    /// <inheritdoc/>
    public Task DeleteAsync(Guid familyId, Guid householdId, Guid savedDishId, CancellationToken cancellationToken = default)
        => DeleteAsync(familyId.ToString(), $"{householdId}_{savedDishId}", cancellationToken);
}
