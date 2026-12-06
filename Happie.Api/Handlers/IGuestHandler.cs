using Happie.Api.Results;
using Happie.Shared.Contracts;

namespace Happie.Api.Handlers;

/// <summary>Handles guest profile management requests.</summary>
public interface IGuestHandler
{
    /// <summary>Returns all active (non-deleted) guests for the given household.</summary>
    Task<IReadOnlyList<GuestDto>> GetActiveGuestsAsync(Guid householdId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Creates a guest with an auto-assigned unused palette color. The name is trimmed and must be 1 to 50 characters.
    /// A password is optional; when given it must be at least 12 characters and differ from every household and guest password.
    /// </summary>
    Task<GuestResult> AddGuestAsync(Guid householdId, string name, string? password, CancellationToken cancellationToken = default);

    /// <summary>
    /// Renames a guest and/or changes the guest's color. Omitted fields are left unchanged.
    /// </summary>
    Task<GuestResult> UpdateGuestAsync(Guid householdId, Guid guestId, string? name, string? color, CancellationToken cancellationToken = default);

    /// <summary>
    /// Sets a new password for a guest, replacing the current one or adding one to a guest without a password.
    /// The password must be at least 12 characters and differ from every household and other guest password.
    /// </summary>
    Task<GuestResult> UpdateGuestPasswordAsync(Guid householdId, Guid guestId, string password, CancellationToken cancellationToken = default);

    /// <summary>Reorders guests by assigning sort order based on the provided list of IDs.</summary>
    Task ReorderGuestsAsync(Guid householdId, List<Guid> orderedIds, CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes a guest. Hard-deletes when the guest has no linked attendance records or comments; soft-deletes otherwise.
    /// </summary>
    Task<DeleteGuestOutcome> DeleteGuestAsync(Guid householdId, Guid guestId, CancellationToken cancellationToken = default);
}
