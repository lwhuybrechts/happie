namespace Happie.Api.Authorization;

/// <summary>Names of the registered authorization policies.</summary>
public static class AuthorizationPolicies
{
    /// <summary>
    /// The policy that opts a function in to guest sessions: any authenticated user passes,
    /// including guests. Functions without a declared policy use the default policy, which
    /// denies guests.
    /// </summary>
    public const string AllowGuests = "AllowGuests";
}
