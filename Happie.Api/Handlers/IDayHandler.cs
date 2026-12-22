using Happie.Shared.Contracts;
using Happie.Api.Domain;
using Happie.Api.Results;
using Happie.Shared.Domain;

namespace Happie.Api.Handlers;

/// <summary>Handles day plan requests.</summary>
public interface IDayHandler
{
    /// <summary>
    /// Returns the full day plan for the given household and date.
    /// Attendance defaults to <c>Unknown</c> for active housemates with no record.
    /// Soft-deleted housemate names are formatted as "Name (deleted)" in historical data.
    /// </summary>
    Task<DayPlanResponse> GetDayPlanAsync(Guid householdId, DateOnly date, CancellationToken ct = default);

    /// <summary>
    /// Upserts the attendance status for a housemate on a given date and writes a history entry.
    /// Returns <c>false</c> if the housemate does not exist in the household.
    /// </summary>
    Task<bool> UpsertAttendanceAsync(Guid householdId, DateOnly date, Guid housemateId, AttendanceStatus status, Guid actingHousemateId, CancellationToken ct = default);

    /// <summary>
    /// Upserts the dish for a household on a given date and writes a history entry.
    /// Returns the outcome of the operation.
    /// </summary>
    Task<DishUpsertResult> UpsertDishAsync(Guid householdId, DateOnly date, string? description, IReadOnlyList<Guid>? savedDishIds, TimeOnly? dinnerTime, int timezoneOffsetMinutes, Guid actingHousemateId, CancellationToken ct = default);

    /// <summary>
    /// Deletes the dish for a household on a given date and writes a history entry.
    /// </summary>
    Task DeleteDishAsync(Guid householdId, DateOnly date, Guid actingHousemateId, CancellationToken ct = default);

    /// <summary>
    /// Upserts the comment for a housemate on a given date and writes a history entry.
    /// Returns <c>false</c> if the housemate does not exist in the household.
    /// </summary>
    Task<bool> UpsertCommentAsync(Guid householdId, DateOnly date, Guid housemateId, string text, Guid actingHousemateId, CancellationToken ct = default);

    /// <summary>
    /// Deletes the comment for a housemate on a given date and writes a history entry.
    /// Returns <c>false</c> if the housemate does not exist in the household.
    /// </summary>
    Task<bool> DeleteCommentAsync(Guid householdId, DateOnly date, Guid housemateId, Guid actingHousemateId, CancellationToken ct = default);

    /// <summary>
    /// Upserts the chef status for a housemate on a given date and writes a history entry.
    /// Returns <c>false</c> if the housemate does not exist or is soft-deleted.
    /// </summary>
    Task<bool> UpsertChefStatusAsync(Guid householdId, DateOnly date, Guid housemateId, bool isChef, Guid actingHousemateId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Adds an active guest to a day by creating an <c>EatingIn</c> attendance record and writes a history entry.
    /// Does nothing when the guest already attends, whether eating in or unsure. Returns <c>false</c> if the guest does not exist, is deleted, or is not a guest.
    /// </summary>
    Task<bool> AddGuestToDayAsync(Guid householdId, DateOnly date, Guid guestId, Guid actingPersonId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Removes a guest from a day by deleting the attendance record and the guest's comment, and writes a history entry.
    /// Does nothing when the guest has neither. Returns <c>false</c> if the guest does not exist or is not a guest.
    /// </summary>
    Task<bool> RemoveGuestFromDayAsync(Guid householdId, DateOnly date, Guid guestId, Guid actingPersonId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Sets the chef status of an attending guest and writes a history entry.
    /// Returns <c>false</c> if the guest does not exist, is deleted, is not a guest, or does not attend that day.
    /// </summary>
    Task<bool> UpsertGuestChefStatusAsync(Guid householdId, DateOnly date, Guid guestId, bool isChef, Guid actingPersonId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Sets the status of an attending guest to <c>EatingIn</c> or <c>Unknown</c>, keeps the chef flag and writes a history entry.
    /// Does nothing when the status is unchanged. Returns <c>false</c> if the guest does not exist, is deleted, is not a guest, or does not attend that day.
    /// Throws <see cref="ArgumentOutOfRangeException"/> for any other status, because a guest leaves the day with <see cref="RemoveGuestFromDayAsync"/>.
    /// </summary>
    Task<bool> UpsertGuestStatusAsync(Guid householdId, DateOnly date, Guid guestId, AttendanceStatus status, Guid actingPersonId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns attendance summaries (housemate color + status) for all days in the given date range.
    /// Only housemates with <c>EatingIn</c> status contribute a color to each day's summary.
    /// </summary>
    Task<CalendarResponse> GetCalendarAsync(Guid householdId, DateOnly from, DateOnly to, CancellationToken ct = default);
}
