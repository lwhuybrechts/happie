using Happie.Api.Constants;
using Happie.Shared.Contracts;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;

namespace Happie.Api.Authorization;

/// <summary>
/// Request-level guards for guest sessions. The <c>AllowGuests</c> policy only decides which
/// functions a guest may call. These guards limit what a guest may do inside those functions:
/// a guest sees the earliest allowed date and later only, and acts on its own person only. Every guard passes for
/// non-guest sessions.
/// </summary>
public static class GuestSessionGuard
{
    /// <summary>Returns true when the invocation belongs to a guest session.</summary>
    public static bool IsGuest(FunctionContext context) =>
        context.Items.TryGetValue(FunctionContextKeys.Role, out var role)
        && role as string == SessionClaims.GuestRoleValue;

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

    /// <summary>Creates the 403 result for a guest session that requests a day before today.</summary>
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
    /// Returns the first lower bound of a date range a guest session may see: the requested
    /// start for non-guest sessions, and the later of the requested start and
    /// <paramref name="earliestDate"/> for guest sessions.
    /// </summary>
    public static DateOnly ClampRangeStart(FunctionContext context, DateOnly from, DateOnly earliestDate) =>
        IsGuest(context) && from < earliestDate ? earliestDate : from;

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
