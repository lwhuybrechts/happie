using Happie.Api.Constants;
using Happie.Api.Infrastructure.Repositories;
using Happie.Shared.Contracts;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;

namespace Happie.Api.Authorization;

/// <summary>
/// Request-level guards for guest sessions. The <c>AllowGuests</c> policy only decides which
/// functions a guest may call. These guards limit what a guest may do inside those functions:
/// a guest reads the earliest allowed date and later plus past days it attended, writes the earliest allowed date and later only, and acts on its own person only. Every guard passes for
/// non-guest sessions.
/// </summary>
public static class GuestSessionGuard
{
    /// <summary>Returns true when the invocation belongs to a guest session.</summary>
    public static bool IsGuest(FunctionContext context) =>
        context.Items.TryGetValue(FunctionContextKeys.Role, out var role)
        && role as string == SessionClaims.GuestRoleValue;

    /// <summary>
    /// Returns the earliest date a guest session may access: yesterday in UTC. Local today is never
    /// earlier than that in any time zone, so no guest is locked out of its own today, at the cost
    /// of sometimes showing one extra past day.
    /// </summary>
    public static DateOnly GetEarliestGuestDate() => DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-1);

    /// <summary>
    /// Returns a 403 result when a guest session requests a date before <paramref name="earliestDate"/>,
    /// and null otherwise.
    /// </summary>
    public static IActionResult? CheckDate(FunctionContext context, DateOnly date, DateOnly earliestDate)
    {
        if (!IsGuest(context) || date >= earliestDate)
            return null;

        return PastDateForbidden();
    }

    /// <summary>
    /// Returns a 403 result when a guest session reads a date before <paramref name="earliestDate"/>
    /// on which the guest does not attend, and null otherwise. Only a past date reads the guest's
    /// attendance record, so today and later add no storage call. Non-guest sessions always pass.
    /// </summary>
    public static async Task<IActionResult?> CheckViewAsync(
        FunctionContext context,
        DateOnly date,
        DateOnly earliestDate,
        IAttendanceRepository attendanceRepository,
        Guid householdId,
        CancellationToken cancellationToken)
    {
        if (!IsGuest(context) || date >= earliestDate)
            return null;

        var guestAttends = false;
        if (context.Items.TryGetValue(FunctionContextKeys.HousemateId, out var guestId) && guestId is Guid pinnedGuestId)
        {
            var record = await attendanceRepository.GetAsync(householdId, date, pinnedGuestId, cancellationToken);
            guestAttends = record?.IsGuestAttending == true;
        }

        if (GuestDayAccess.CanView(date, earliestDate, guestAttends))
            return null;

        return ViewForbidden();
    }

    /// <summary>Creates the 403 result for a guest session that reads a past day it did not attend.</summary>
    public static ObjectResult ViewForbidden() =>
        CreateForbiddenResult("Guests can only access today, upcoming days, and days they attended.");

    /// <summary>Creates the 403 result for a guest session that writes to a day before the earliest guest date.</summary>
    public static ObjectResult PastDateForbidden() =>
        CreateForbiddenResult("Guests can only access today and upcoming days.");

    /// <summary>
    /// Returns a 403 result when a guest session targets a person other than the pinned person,
    /// and null otherwise. Guest tokens without a pinned person never match.
    /// </summary>
    public static IActionResult? CheckSelf(FunctionContext context, Guid targetPersonId)
    {
        if (!IsGuest(context))
            return null;

        if (context.Items.TryGetValue(FunctionContextKeys.PersonId, out var personId) && personId is Guid pinnedPersonId && pinnedPersonId == targetPersonId)
            return null;

        return CreateForbiddenResult("Guests can only change their own data.");
    }

    /// <summary>
    /// Returns a 403 result when a guest session tries to change a name, and null otherwise.
    /// A guest may change its own color but not its own name.
    /// </summary>
    public static IActionResult? CheckNoNameChange(FunctionContext context, string? name)
    {
        if (!IsGuest(context) || name is null)
            return null;

        return CreateForbiddenResult("Guests cannot change their name.");
    }

    /// <summary>Creates a 403 result using the standard error envelope.</summary>
    private static ObjectResult CreateForbiddenResult(string message) =>
        new(new ApiErrorResponse(message, ApiErrorCodes.Forbidden))
        {
            StatusCode = 403,
        };
}
