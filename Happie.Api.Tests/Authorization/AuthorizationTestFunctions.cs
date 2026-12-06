using Happie.Api.Authorization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Azure.Functions.Worker;

namespace Happie.Api.Tests.Authorization;

/// <summary>
/// Fixture functions carrying standard <c>Authorize</c> and <c>AllowAnonymous</c> attributes so
/// the metadata resolver and the authorizer can be tested against real attributes.
/// </summary>
public static class AuthorizationTestFunctions
{
    /// <summary>The name of the test-only policy that requires a personId claim.</summary>
    public const string TestOnlyPolicy = "TestOnlyPolicy";

    /// <summary>Function without any attribute, so the default policy applies.</summary>
    [Function("FixtureDefaultEndpoint")]
    public static Task DefaultEndpointAsync() => Task.CompletedTask;

    /// <summary>Guest-accessible function.</summary>
    [Function("FixtureAllowGuestsEndpoint")]
    [Authorize(Policy = AuthorizationPolicies.AllowGuests)]
    public static Task AllowGuestsEndpointAsync() => Task.CompletedTask;

    /// <summary>Anonymous function, callable without a token.</summary>
    [Function("FixtureAnonymousEndpoint")]
    [AllowAnonymous]
    public static Task AnonymousEndpointAsync() => Task.CompletedTask;

    /// <summary>Function carrying a different named policy.</summary>
    [Function("FixtureTestOnlyPolicyEndpoint")]
    [Authorize(Policy = TestOnlyPolicy)]
    public static Task TestOnlyPolicyEndpointAsync() => Task.CompletedTask;

    /// <summary>Function that requires a role.</summary>
    [Function("FixtureRoleEndpoint")]
    [Authorize(Roles = "guest")]
    public static Task RoleEndpointAsync() => Task.CompletedTask;
}
