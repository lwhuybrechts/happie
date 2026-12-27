using Happie.Api.Domain;
using Happie.Api.Infrastructure.Entities;
using Happie.Api.Infrastructure.Mappers;

namespace Happie.Api.Infrastructure.Repositories;

/// <summary>Repository for the public dish family index backed by Azure Table Storage.</summary>
public class PublicDishFamilyRepository : BaseRepository<PublicDishFamilyEntity>, IPublicDishFamilyRepository
{
    private const string TableName = "PublicDishFamilies";
    private readonly IPublicDishFamilyMapper _mapper;

    /// <summary>Initializes a new instance of <see cref="PublicDishFamilyRepository"/>.</summary>
    public PublicDishFamilyRepository(ITableStorageClient client, IPublicDishFamilyMapper mapper)
        : base(client, TableName)
    {
        _mapper = mapper;
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<PublicDishFamily>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        var entities = await QueryByPartitionAsync(PublicDishFamilyEntity.FamiliesPartitionKey, cancellationToken);
        return entities.Select(x => _mapper.ToModel(x)).ToList();
    }

    /// <inheritdoc/>
    public Task UpsertAsync(PublicDishFamily family, CancellationToken cancellationToken = default)
        => UpsertAsync(_mapper.ToEntity(family), cancellationToken);

    /// <inheritdoc/>
    public Task DeleteAsync(Guid familyId, CancellationToken cancellationToken = default)
        => DeleteAsync(PublicDishFamilyEntity.FamiliesPartitionKey, familyId.ToString(), cancellationToken);
}
