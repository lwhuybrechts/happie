using Happie.Api.Domain;
using Happie.Api.Infrastructure.Repositories;
using Happie.Api.Results;
using Happie.Shared.Contracts;
using Happie.Shared.Domain;

namespace Happie.Api.Handlers;

/// <summary>Handles guest profile management operations.</summary>
public class GuestHandler : IGuestHandler
{
    private const int MinimumPasswordLength = 12;
    private const int MaximumNameLength = 50;

    private readonly IHousemateRepository _housemateRepository;
    private readonly IHouseholdRepository _householdRepository;
    private readonly IAttendanceRepository _attendanceRepository;
    private readonly ICommentRepository _commentRepository;
    private readonly IPushSubscriptionRepository _pushSubscriptionRepository;
    private readonly INotificationPreferencesRepository _notificationPreferencesRepository;

    /// <summary>Initializes a new instance of <see cref="GuestHandler"/>.</summary>
    public GuestHandler(
        IHousemateRepository housemateRepository,
        IHouseholdRepository householdRepository,
        IAttendanceRepository attendanceRepository,
        ICommentRepository commentRepository,
        IPushSubscriptionRepository pushSubscriptionRepository,
        INotificationPreferencesRepository notificationPreferencesRepository)
    {
        _notificationPreferencesRepository = notificationPreferencesRepository;
        _housemateRepository = housemateRepository;
        _householdRepository = householdRepository;
        _attendanceRepository = attendanceRepository;
        _commentRepository = commentRepository;
        _pushSubscriptionRepository = pushSubscriptionRepository;
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<GuestDto>> GetActiveGuestsAsync(Guid householdId, CancellationToken cancellationToken = default)
    {
        var persons = await _housemateRepository.GetAllAsync(householdId, cancellationToken);

        return persons
            .Where(x => x.Kind == PersonKind.Guest && !x.IsDeleted)
            .OrderBy(x => x.SortOrder)
            .ThenBy(x => x.Name, StringComparer.OrdinalIgnoreCase)
            .Select(x => ToDto(x))
            .ToList();
    }

    /// <inheritdoc/>
    public async Task<GuestResult> AddGuestAsync(Guid householdId, string name, string? password, CancellationToken cancellationToken = default)
    {
        var trimmedName = name.Trim();
        if (trimmedName.Length == 0 || trimmedName.Length > MaximumNameLength)
            return new GuestResult(GuestOutcome.ValidationError, ErrorMessage: "Name must be between 1 and 50 characters.");

        string? passwordHash = null;
        if (password is not null)
        {
            if (password.Length < MinimumPasswordLength)
                return new GuestResult(GuestOutcome.ValidationError, ErrorMessage: "Guest password must be at least 12 characters.");

            if (await IsPasswordInUseAsync(password, cancellationToken))
                return new GuestResult(GuestOutcome.ValidationError, ErrorMessage: "This password is already in use.");

            passwordHash = BCrypt.Net.BCrypt.HashPassword(password);
        }

        var persons = await _housemateRepository.GetAllAsync(householdId, cancellationToken);
        var activePersons = persons.Where(x => !x.IsDeleted).ToList();
        var usedColors = activePersons
            .Select(x => x.Color)
            .ToHashSet();
        var color = HousemateColors.Palette.FirstOrDefault(x => !usedColors.Contains(x))
            ?? HousemateColors.Palette[0];

        var activeGuests = activePersons.Where(x => x.Kind == PersonKind.Guest).ToList();
        var nextSortOrder = activeGuests.Count > 0
            ? activeGuests.Max(x => x.SortOrder) + 1
            : 0;

        var guest = new Housemate(Guid.NewGuid(), householdId, trimmedName, color, false, nextSortOrder, Kind: PersonKind.Guest, PasswordHash: passwordHash);
        await _housemateRepository.UpsertAsync(guest, cancellationToken);

        return new GuestResult(GuestOutcome.Success, ToDto(guest));
    }

    /// <inheritdoc/>
    public async Task<GuestResult> UpdateGuestAsync(Guid householdId, Guid guestId, string? name, string? color, CancellationToken cancellationToken = default)
    {
        if (name is null && color is null)
            return new GuestResult(GuestOutcome.ValidationError, ErrorMessage: "At least one of name or color must be provided.");

        string? trimmedName = null;
        if (name is not null)
        {
            trimmedName = name.Trim();
            if (trimmedName.Length == 0 || trimmedName.Length > MaximumNameLength)
                return new GuestResult(GuestOutcome.ValidationError, ErrorMessage: "Name must be between 1 and 50 characters.");
        }

        if (color is not null && !HousemateColors.Palette.Contains(color))
            return new GuestResult(GuestOutcome.ValidationError, ErrorMessage: "Color must be a value from the predefined palette.");

        var guest = await GetActiveGuestAsync(householdId, guestId, cancellationToken);
        if (guest is null)
            return new GuestResult(GuestOutcome.NotFound);

        // Colors are unique among all active persons, housemates and guests alike.
        if (color is not null && color != guest.Color)
        {
            var persons = await _housemateRepository.GetAllAsync(householdId, cancellationToken);
            var colorInUse = persons.Any(x => !x.IsDeleted && x.Id != guestId && x.Color == color);
            if (colorInUse)
                return new GuestResult(GuestOutcome.ColorConflict, ErrorMessage: "This color is already in use by another person.");
        }

        var updated = guest with { Name = trimmedName ?? guest.Name, Color = color ?? guest.Color };
        await _housemateRepository.UpsertAsync(updated, cancellationToken);

        return new GuestResult(GuestOutcome.Success, ToDto(updated));
    }

    /// <inheritdoc/>
    public async Task<GuestResult> UpdateGuestPasswordAsync(Guid householdId, Guid guestId, string password, CancellationToken cancellationToken = default)
    {
        if (password.Length < MinimumPasswordLength)
            return new GuestResult(GuestOutcome.ValidationError, ErrorMessage: "Guest password must be at least 12 characters.");

        var guest = await GetActiveGuestAsync(householdId, guestId, cancellationToken);
        if (guest is null)
            return new GuestResult(GuestOutcome.NotFound);

        // The guest's own current password does not count as in use, so it may be set again.
        if (await IsPasswordInUseAsync(password, cancellationToken, guestId))
            return new GuestResult(GuestOutcome.ValidationError, ErrorMessage: "This password is already in use.");

        var updated = guest with { PasswordHash = BCrypt.Net.BCrypt.HashPassword(password) };
        await _housemateRepository.UpsertAsync(updated, cancellationToken);

        return new GuestResult(GuestOutcome.Success, ToDto(updated));
    }

    /// <inheritdoc/>
    public async Task ReorderGuestsAsync(Guid householdId, List<Guid> orderedIds, CancellationToken cancellationToken = default)
    {
        var persons = await _housemateRepository.GetAllAsync(householdId, cancellationToken);
        var guests = persons.Where(x => x.Kind == PersonKind.Guest && !x.IsDeleted).ToList();

        for (var index = 0; index < orderedIds.Count; index++)
        {
            var guest = guests.FirstOrDefault(x => x.Id == orderedIds[index]);
            if (guest is not null && guest.SortOrder != index)
                await _housemateRepository.UpsertAsync(guest with { SortOrder = index }, cancellationToken);
        }
    }

    /// <inheritdoc/>
    public async Task<DeleteGuestOutcome> DeleteGuestAsync(Guid householdId, Guid guestId, CancellationToken cancellationToken = default)
    {
        var guest = await GetActiveGuestAsync(householdId, guestId, cancellationToken);
        if (guest is null)
            return DeleteGuestOutcome.NotFound;

        // A removed guest must stop receiving push notifications, for hard and soft deletes alike.
        await _pushSubscriptionRepository.DeleteAllByPersonAsync(householdId, guestId, cancellationToken);
        await _notificationPreferencesRepository.DeleteAsync(householdId, guestId, cancellationToken);

        var attendanceRecords = await _attendanceRepository.GetAllByHouseholdAsync(householdId, cancellationToken);
        var hasLinkedRecords = attendanceRecords.Any(x => x.HousemateId == guestId);

        if (!hasLinkedRecords)
        {
            var comments = await _commentRepository.GetAllByHouseholdAsync(householdId, cancellationToken);
            hasLinkedRecords = comments.Any(x => x.HousemateId == guestId);
        }

        // Linked records keep the history readable, so they force a soft delete.
        if (hasLinkedRecords)
            await _housemateRepository.UpsertAsync(guest with { IsDeleted = true }, cancellationToken);
        else
            await _housemateRepository.DeleteAsync(householdId, guestId, cancellationToken);

        return DeleteGuestOutcome.Success;
    }

    private async Task<Housemate?> GetActiveGuestAsync(Guid householdId, Guid guestId, CancellationToken cancellationToken)
    {
        var person = await _housemateRepository.GetAsync(householdId, guestId, cancellationToken);

        return person is not null && person.Kind == PersonKind.Guest && !person.IsDeleted
            ? person
            : null;
    }

    // Login matches a password against every household and every active guest, so it must be unique across all of them.
    private async Task<bool> IsPasswordInUseAsync(string password, CancellationToken cancellationToken, Guid? excludedGuestId = null)
    {
        var households = await _householdRepository.GetAllAsync(cancellationToken);
        if (households.Any(x => BCrypt.Net.BCrypt.Verify(password, x.PasswordHash)))
            return true;

        foreach (var household in households)
        {
            var persons = await _housemateRepository.GetAllAsync(household.Id, cancellationToken);
            var guestHashes = persons
                .Where(x => x.Kind == PersonKind.Guest && !x.IsDeleted && x.PasswordHash is not null && x.Id != excludedGuestId)
                .Select(x => x.PasswordHash!);

            if (guestHashes.Any(x => BCrypt.Net.BCrypt.Verify(password, x)))
                return true;
        }

        return false;
    }

    private static GuestDto ToDto(Housemate guest) =>
        new(guest.Id, guest.Name, guest.Color, guest.PasswordHash is not null, guest.SortOrder);
}
