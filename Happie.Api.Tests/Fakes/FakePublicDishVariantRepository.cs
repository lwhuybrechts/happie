using Happie.Api.Domain;
using Happie.Api.Infrastructure.Repositories;

namespace Happie.Api.Tests.Fakes;

/// <summary>In-memory public dish variant index repository for property tests.</summary>
public class FakePublicDishVariantRepository : IPublicDishVariantRepository
{
    private readonly object _lock = new();

    private readonly Dictionary<(Guid FamilyId, Guid HouseholdId, Guid SavedDishId), PublicDishVariant> _items = new();

    /// <summary>Gets a copy of every stored variant row across all families.</summary>
    public IReadOnlyList<PublicDishVariant> All
    {
        get
        {
            lock (_lock)
                return _items.Values.ToList();
        }
    }

    /// <inheritdoc/>
    public Task<IReadOnlyList<PublicDishVariant>> GetByFamilyAsync(Guid familyId, CancellationToken cancellationToken = default)
    {
        lock (_lock)
        {
            IReadOnlyList<PublicDishVariant> result = _items.Values.Where(x => x.FamilyId == familyId).ToList();
            return Task.FromResult(result);
        }
    }

    /// <inheritdoc/>
    public Task<PublicDishVariant?> GetAsync(Guid familyId, Guid householdId, Guid savedDishId, CancellationToken cancellationToken = default)
    {
        lock (_lock)
            return Task.FromResult(_items.GetValueOrDefault((familyId, householdId, savedDishId)));
    }

    /// <inheritdoc/>
    public Task UpsertAsync(PublicDishVariant variant, CancellationToken cancellationToken = default)
    {
        lock (_lock)
            _items[(variant.FamilyId, variant.HouseholdId, variant.SavedDishId)] = variant;

        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task DeleteAsync(Guid familyId, Guid householdId, Guid savedDishId, CancellationToken cancellationToken = default)
    {
        lock (_lock)
            _items.Remove((familyId, householdId, savedDishId));

        return Task.CompletedTask;
    }
}
