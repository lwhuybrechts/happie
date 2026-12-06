using System.Security.Claims;

namespace Happie.Api.Authorization;

/// <summary>
/// Resolves the session claims of the authenticated principal into the values the handlers
/// need. Housemate tokens carry only a householdId claim and select the acting person with the
/// X-Housemate-Id header; guest tokens (issued from task 3.1 onward) additionally pin a
/// personId and a role claim.
/// </summary>
public static class SessionClaims
{
    /// <summary>Claim holding the authenticated household ID.</summary>
    public const string HouseholdIdClaim = "householdId";

    /// <summary>Claim holding the pinned person ID of a guest session.</summary>
    public const string PersonIdClaim = "personId";

    /// <summary>Claim holding the session role, e.g. "guest".</summary>
    public const string RoleClaim = "role";

    /// <summary>Role value identifying a guest session.</summary>
    public const string GuestRoleValue = "guest";

    /// <summary>Returns true when the principal carries the guest role claim.</summary>
    public static bool IsGuest(ClaimsPrincipal principal) =>
        principal.FindFirst(RoleClaim)?.Value == GuestRoleValue;

    /// <summary>
    /// Resolves the household ID from the householdId claim.
    /// Returns true on success and sets <paramref name="householdId"/>.
    /// </summary>
    public static bool TryResolveHousehold(ClaimsPrincipal principal, out Guid householdId)
    {
        householdId = Guid.Empty;

        var claim = principal.FindFirst(HouseholdIdClaim);
        return claim is not null && Guid.TryParse(claim.Value, out householdId);
    }

    /// <summary>
    /// Resolves the acting person. When the token pins a personId (guest sessions) the pinned
    /// value wins and the header, when present, must match it; housemate tokens resolve the
    /// X-Housemate-Id header. Returns true on success, sets <paramref name="actingPersonId"/>,
    /// and sets <paramref name="headerMismatch"/> when the header contradicts the pinned person.
    /// </summary>
    public static bool TryResolveActingPerson(ClaimsPrincipal principal, string? housemateIdHeader, out Guid actingPersonId, out bool headerMismatch)
    {
        actingPersonId = Guid.Empty;
        headerMismatch = false;

        var personIdClaim = principal.FindFirst(PersonIdClaim);

        if (personIdClaim is not null && Guid.TryParse(personIdClaim.Value, out var pinnedPersonId))
        {
            // Guest sessions are pinned: the header, when present, must match the pinned person.
            if (!string.IsNullOrWhiteSpace(housemateIdHeader) && Guid.TryParse(housemateIdHeader, out var headerValue) && headerValue != pinnedPersonId)
            {
                headerMismatch = true;
                return false;
            }

            actingPersonId = pinnedPersonId;
            return true;
        }

        return !string.IsNullOrWhiteSpace(housemateIdHeader) && Guid.TryParse(housemateIdHeader, out actingPersonId);
    }
}
