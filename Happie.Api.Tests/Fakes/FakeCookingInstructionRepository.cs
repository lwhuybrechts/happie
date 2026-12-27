using Happie.Api.Domain;
using Happie.Api.Infrastructure.Repositories;

namespace Happie.Api.Tests.Fakes;

/// <summary>In-memory cooking instruction repository for property tests.</summary>
public class FakeCookingInstructionRepository : ICookingInstructionRepository
{
    private readonly object _lock = new();

    private readonly Dictionary<(Guid HouseholdId, Guid SavedDishId, Guid InstructionId), CookingInstruction> _items = new();

    /// <inheritdoc/>
    public Task<IReadOnlyList<CookingInstruction>> GetAllAsync(Guid householdId, Guid savedDishId, CancellationToken cancellationToken = default)
    {
        lock (_lock)
        {
            IReadOnlyList<CookingInstruction> result = _items.Values
                .Where(x => x.HouseholdId == householdId && x.SavedDishId == savedDishId)
                .OrderBy(x => x.SortOrder)
                .ToList();
            return Task.FromResult(result);
        }
    }

    /// <inheritdoc/>
    public Task<IReadOnlyList<CookingInstruction>> GetAllByHouseholdAsync(Guid householdId, CancellationToken cancellationToken = default)
    {
        lock (_lock)
        {
            IReadOnlyList<CookingInstruction> result = _items.Values.Where(x => x.HouseholdId == householdId).ToList();
            return Task.FromResult(result);
        }
    }

    /// <inheritdoc/>
    public Task BatchUpsertAsync(IReadOnlyList<CookingInstruction> instructions, CancellationToken cancellationToken = default)
    {
        lock (_lock)
        {
            foreach (var instruction in instructions)
                _items[(instruction.HouseholdId, instruction.SavedDishId, instruction.Id)] = instruction;
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task BatchDeleteAsync(Guid householdId, IReadOnlyList<(Guid SavedDishId, Guid InstructionId)> keys, CancellationToken cancellationToken = default)
    {
        lock (_lock)
        {
            foreach (var key in keys)
                _items.Remove((householdId, key.SavedDishId, key.InstructionId));
        }

        return Task.CompletedTask;
    }
}
