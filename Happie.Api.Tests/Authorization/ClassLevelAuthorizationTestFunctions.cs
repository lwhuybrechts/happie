using Microsoft.AspNetCore.Authorization;
using Microsoft.Azure.Functions.Worker;

namespace Happie.Api.Tests.Authorization;

/// <summary>Fixture with class-level authenticated-only authorization.</summary>
[Authorize]
public class ClassLevelAuthorizationTestFunctions
{
    /// <summary>Inherits the class-level authenticated-only authorization.</summary>
    [Function("FixtureClassLevelEndpoint")]
    public Task ClassLevelEndpointAsync() => Task.CompletedTask;
}
