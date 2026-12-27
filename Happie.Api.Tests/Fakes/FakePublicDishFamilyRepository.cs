using Happie.Api.Domain;
using Happie.Api.Infrastructure.Repositories;

namespace Happie.Api.Tests.Fakes;

/// <summary>In-memory public dish family index repository for property tests.</summary>
public class FakePublicDishFamilyRepository : IPublicDishFamilyRepository
{
    private readonly object _lock = new();

    private readonly Dictionary<Guid, PublicDishFamily> _items = new();

    /// <inheritdoc/>
    public Task<IReadOnlyList<PublicDishFamily>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        lock (_lock)
        {
            IReadOnlyList<PublicDishFamily> result = _items.Values.ToList();
            return Task.FromResult(result);
        }
    }

    /// <inheritdoc/>
    public Task UpsertAsync(PublicDishFamily family, CancellationToken cancellationToken = default)
    {
        lock (_lock)
            _items[family.FamilyId] = family;

        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task DeleteAsync(Guid familyId, CancellationToken cancellationToken = default)
    {
        lock (_lock)
            _items.Remove(familyId);

        return Task.CompletedTask;
    }
}
