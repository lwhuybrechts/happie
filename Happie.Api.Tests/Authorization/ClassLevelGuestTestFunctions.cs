using Happie.Api.Authorization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Azure.Functions.Worker;

namespace Happie.Api.Tests.Authorization;

/// <summary>Fixture with class-level guest access.</summary>
[Authorize(Policy = AuthorizationPolicies.AllowGuests)]
public static class ClassLevelGuestTestFunctions
{
    /// <summary>Gets the class-level AllowGuests policy.</summary>
    [Function("FixtureClassLevelGuestEndpoint")]
    public static Task ClassLevelGuestEndpointAsync() => Task.CompletedTask;

    /// <summary>Overrides the class-level policy with AllowAnonymous.</summary>
    [Function("FixtureClassLevelAnonymousOverride")]
    [AllowAnonymous]
    public static Task ClassLevelAnonymousOverrideAsync() => Task.CompletedTask;
}
