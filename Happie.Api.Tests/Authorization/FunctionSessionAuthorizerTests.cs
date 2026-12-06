using Happie.Api.Authorization;
using Happie.Api.Constants;
using Happie.Api.Tests.Middleware;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Happie.Api.Tests.Authorization;

/// <summary>
/// Tests for <see cref="FunctionSessionAuthorizer"/> and <see cref="FunctionAuthorizationMetadataResolver"/>
/// running against the real ASP.NET Core authentication and authorization registration used by
/// the Functions app, with fixture functions from the test assembly.
/// </summary>
public class FunctionSessionAuthorizerTests
{
    private const string SigningKey = "configured-signing-key-that-is-long-enough-for-hmac-sha256";

    private readonly ServiceProvider _serviceProvider;
    private readonly CapturingLogger<FunctionAuthorizationMetadataResolver> _resolverLogger = new();

    /// <summary>Initializes a new instance of <see cref="FunctionSessionAuthorizerTests"/>.</summary>
    public FunctionSessionAuthorizerTests()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["JwtSigningKey"] = SigningKey })
            .Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddFunctionsAuthorization();

        // A test-only policy without an authentication scheme, to prove that declared policies are enforced.
        services.AddAuthorizationBuilder()
            .AddPolicy(AuthorizationTestFunctions.TestOnlyPolicy, policy => policy.RequireClaim(SessionClaims.PersonIdClaim));

        // Resolve functions from the test assembly instead of the API assembly.
        services.AddSingleton(new FunctionAuthorizationMetadataResolver(typeof(AuthorizationTestFunctions).Assembly, _resolverLogger));

        _serviceProvider = services.BuildServiceProvider();
    }

    /// <summary>A housemate token without a role claim passes default-policy and AllowGuests functions and resolves the identity.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AuthorizeAsync_HousemateTokenWithoutRoleClaim_Succeeds(bool allowGuestsFunction)
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var housemateId = Guid.NewGuid();
        var entryPoint = allowGuestsFunction ? AllowGuestsEndpoint : DefaultEndpoint;

        // Act.
        var result = await RunAsync(entryPoint, Bearer(householdId), housemateId.ToString());

        // Assert.
        Assert.True(result.Succeeded);
        Assert.False(result.IsAnonymous);
        Assert.Equal(householdId, result.HouseholdId);
        Assert.Equal(housemateId, result.ActingPersonId);
        Assert.Null(result.PersonId);
        Assert.Null(result.Role);
    }

    /// <summary>A token in the legacy format (no iss or aud, JwtSecurityTokenHandler) passes the full authorizer flow.</summary>
    [Fact]
    public async Task AuthorizeAsync_LegacyFormatToken_Succeeds()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var housemateId = Guid.NewGuid();
        var token = JwtTokenFactory.CreateLegacy(householdId, SigningKey, DateTime.UtcNow.AddDays(30));

        // Act.
        var result = await RunAsync(DefaultEndpoint, "Bearer " + token, housemateId.ToString());

        // Assert.
        Assert.True(result.Succeeded);
        Assert.Equal(householdId, result.HouseholdId);
        Assert.Equal(housemateId, result.ActingPersonId);
    }

    /// <summary>A new token with a different issuer and audience is accepted for now (step one: not validated yet).</summary>
    [Fact]
    public async Task AuthorizeAsync_TokenWithDifferentIssuerAndAudience_StillSucceedsBecauseNotValidatedYet()
    {
        // Arrange.
        var token = JwtTokenFactory.Create(
            Guid.NewGuid(), null, null, SigningKey, DateTime.UtcNow.AddHours(1), "other-issuer", "other-audience");

        // Act.
        var result = await RunAsync(DefaultEndpoint, "Bearer " + token, Guid.NewGuid().ToString());

        // Assert.
        Assert.True(result.Succeeded);
    }

    /// <summary>After a successful authorization HttpContext.User is the authenticated principal.</summary>
    [Fact]
    public async Task AuthorizeAsync_Success_SetsHttpContextUser()
    {
        // Arrange.
        var householdId = Guid.NewGuid();

        // Act.
        var (result, httpContext) = await RunWithHttpContextAsync(DefaultEndpoint, Bearer(householdId), Guid.NewGuid().ToString());

        // Assert.
        Assert.True(result.Succeeded);
        Assert.True(httpContext.User.Identity!.IsAuthenticated);
        Assert.Equal(householdId.ToString(), httpContext.User.FindFirst(SessionClaims.HouseholdIdClaim)?.Value);
    }

    /// <summary>HttpContext.User stays unauthenticated for anonymous functions and for failed requests.</summary>
    [Theory]
    [InlineData("ANONYMOUS")]
    [InlineData("MISSINGTOKEN")]
    [InlineData("BADTOKEN")]
    [InlineData("MISSINGHEADER")]
    [InlineData("GUESTFORBIDDEN")]
    public async Task AuthorizeAsync_NotAuthorized_LeavesHttpContextUserUnauthenticated(string scenario)
    {
        // Arrange.
        var guestId = Guid.NewGuid();

        // Act.
        var (result, httpContext) = scenario switch
        {
            "ANONYMOUS" => await RunWithHttpContextAsync(AnonymousEndpoint, Bearer(Guid.NewGuid()), Guid.NewGuid().ToString()),
            "MISSINGTOKEN" => await RunWithHttpContextAsync(DefaultEndpoint, null, Guid.NewGuid().ToString()),
            "BADTOKEN" => await RunWithHttpContextAsync(DefaultEndpoint, Bearer(Guid.NewGuid(), key: "a-different-signing-key-that-is-long-enough-for-hmac"), Guid.NewGuid().ToString()),
            "MISSINGHEADER" => await RunWithHttpContextAsync(DefaultEndpoint, Bearer(Guid.NewGuid()), null),
            _ => await RunWithHttpContextAsync(DefaultEndpoint, Bearer(Guid.NewGuid(), guestId, "guest"), guestId.ToString()),
        };

        // Assert.
        Assert.Equal(scenario == "ANONYMOUS", result.Succeeded);
        Assert.False(httpContext.User.Identity?.IsAuthenticated ?? false);
    }

    /// <summary>A guest token is rejected with 403 FORBIDDEN on a function without a declared policy.</summary>
    [Fact]
    public async Task AuthorizeAsync_GuestOnDefaultPolicyFunction_Returns403()
    {
        // Arrange.
        var guestId = Guid.NewGuid();

        // Act.
        var result = await RunAsync(DefaultEndpoint, Bearer(Guid.NewGuid(), guestId, "guest"), guestId.ToString());

        // Assert.
        Assert.False(result.Succeeded);
        Assert.Equal(403, result.StatusCode);
        Assert.Equal(ApiErrorCodes.Forbidden, result.Code);
    }

    /// <summary>A guest token passes an AllowGuests function and exposes the pinned person and role.</summary>
    [Fact]
    public async Task AuthorizeAsync_GuestOnAllowGuestsFunction_Succeeds()
    {
        // Arrange.
        var guestId = Guid.NewGuid();

        // Act.
        var result = await RunAsync(AllowGuestsEndpoint, Bearer(Guid.NewGuid(), guestId, "guest"), guestId.ToString());

        // Assert.
        Assert.True(result.Succeeded);
        Assert.Equal(guestId, result.ActingPersonId);
        Assert.Equal(guestId, result.PersonId);
        Assert.Equal("guest", result.Role);
    }

    /// <summary>A class-level [Authorize] without a policy uses the default policy, which denies guests.</summary>
    [Fact]
    public async Task AuthorizeAsync_GuestOnClassLevelPlainAuthorize_Returns403()
    {
        // Arrange.
        var guestId = Guid.NewGuid();
        var entryPoint = EntryPoint(typeof(ClassLevelAuthorizationTestFunctions), nameof(ClassLevelAuthorizationTestFunctions.ClassLevelEndpointAsync));

        // Act.
        var result = await RunAsync(entryPoint, Bearer(Guid.NewGuid(), guestId, "guest"), guestId.ToString());

        // Assert.
        Assert.Equal(403, result.StatusCode);
    }

    /// <summary>A class-level AllowGuests policy applies to its function methods.</summary>
    [Fact]
    public async Task AuthorizeAsync_GuestOnClassLevelAllowGuests_Succeeds()
    {
        // Arrange.
        var guestId = Guid.NewGuid();
        var entryPoint = EntryPoint(typeof(ClassLevelGuestTestFunctions), nameof(ClassLevelGuestTestFunctions.ClassLevelGuestEndpointAsync));

        // Act.
        var result = await RunAsync(entryPoint, Bearer(Guid.NewGuid(), guestId, "guest"), guestId.ToString());

        // Assert.
        Assert.True(result.Succeeded);
    }

    /// <summary>A declared policy other than AllowGuests is enforced: 403 when it is not met, success when it is met.</summary>
    [Fact]
    public async Task AuthorizeAsync_FunctionWithOtherDeclaredPolicy_EnforcesThePolicy()
    {
        // Arrange.
        var guestId = Guid.NewGuid();

        // Act.
        var housemateResult = await RunAsync(TestOnlyPolicyEndpoint, Bearer(Guid.NewGuid()), Guid.NewGuid().ToString());
        var guestResult = await RunAsync(TestOnlyPolicyEndpoint, Bearer(Guid.NewGuid(), guestId, "guest"), guestId.ToString());

        // Assert.
        Assert.Equal(403, housemateResult.StatusCode);
        Assert.Equal(ApiErrorCodes.Forbidden, housemateResult.Code);
        Assert.True(guestResult.Succeeded);
    }

    /// <summary>Authorize(Roles) is enforced against the role claim.</summary>
    [Fact]
    public async Task AuthorizeAsync_FunctionWithRoles_EnforcesTheRole()
    {
        // Arrange.
        var guestId = Guid.NewGuid();

        // Act.
        var housemateResult = await RunAsync(RoleEndpoint, Bearer(Guid.NewGuid()), Guid.NewGuid().ToString());
        var guestResult = await RunAsync(RoleEndpoint, Bearer(Guid.NewGuid(), guestId, "guest"), guestId.ToString());

        // Assert.
        Assert.Equal(403, housemateResult.StatusCode);
        Assert.True(guestResult.Succeeded);
    }

    /// <summary>Anonymous functions skip authentication: no token needed, no identity resolved.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData("Bearer not-a-jwt")]
    public async Task AuthorizeAsync_AnonymousFunction_SkipsAuthentication(string? authorization)
    {
        // Arrange.
        var endpoint = AnonymousEndpoint;

        // Act.
        var result = await RunAsync(endpoint, authorization, housemateId: null);

        // Assert.
        Assert.True(result.Succeeded);
        Assert.True(result.IsAnonymous);
    }

    /// <summary>A method-level AllowAnonymous overrides a class-level Authorize.</summary>
    [Fact]
    public async Task AuthorizeAsync_MethodAllowAnonymousOverridesClassAuthorize_Succeeds()
    {
        // Arrange.
        var entryPoint = EntryPoint(typeof(ClassLevelGuestTestFunctions), nameof(ClassLevelGuestTestFunctions.ClassLevelAnonymousOverrideAsync));

        // Act.
        var result = await RunAsync(entryPoint, authorization: null, housemateId: null);

        // Assert.
        Assert.True(result.IsAnonymous);
    }

    /// <summary>An entry point that cannot be resolved fails closed: default policy, never anonymous, warning logged.</summary>
    [Theory]
    [InlineData("")]
    [InlineData("NoDots")]
    [InlineData("Happie.Api.Tests.Authorization.DoesNotExist.Method")]
    [InlineData("Happie.Api.Tests.Authorization.AuthorizationTestFunctions.DoesNotExist")]
    public async Task AuthorizeAsync_UnresolvableEntryPoint_FailsClosed(string entryPoint)
    {
        // Arrange.
        var guestId = Guid.NewGuid();

        // Act.
        var anonymousResult = await RunAsync(entryPoint, authorization: null, housemateId: null);
        var guestResult = await RunAsync(entryPoint, Bearer(Guid.NewGuid(), guestId, "guest"), guestId.ToString());
        var housemateResult = await RunAsync(entryPoint, Bearer(Guid.NewGuid()), Guid.NewGuid().ToString());

        // Assert.
        Assert.False(anonymousResult.IsAnonymous);
        Assert.Equal(401, anonymousResult.StatusCode);
        Assert.Equal(403, guestResult.StatusCode);
        Assert.True(housemateResult.Succeeded);
        Assert.Single(_resolverLogger.Entries, x => x.Level == LogLevel.Warning);
    }

    /// <summary>The resolver returns the cached metadata instance for a function ID.</summary>
    [Fact]
    public void Resolve_SameFunctionIdTwice_ReturnsCachedMetadata()
    {
        // Arrange.
        var resolver = _serviceProvider.GetRequiredService<FunctionAuthorizationMetadataResolver>();

        // Act.
        var first = resolver.Resolve("function-id", AllowGuestsEndpoint);
        var second = resolver.Resolve("function-id", AllowGuestsEndpoint);

        // Assert.
        Assert.Same(first, second);
        Assert.Equal(AuthorizationPolicies.AllowGuests, Assert.Single(first.AuthorizeData).Policy);
    }

    /// <summary>
    /// Documents the framework behavior the authorizer relies on: without declared authorize data,
    /// CombineAsync returns the fallback policy, which is null because none is configured.
    /// </summary>
    [Fact]
    public async Task CombineAsync_WithoutAuthorizeData_ReturnsNullAndDefaultPolicyIsAvailable()
    {
        // Arrange.
        var policyProvider = _serviceProvider.GetRequiredService<IAuthorizationPolicyProvider>();

        // Act.
        var combined = await AuthorizationPolicy.CombineAsync(policyProvider, []);
        var defaultPolicy = await policyProvider.GetDefaultPolicyAsync();

        // Assert.
        Assert.Null(combined);
        Assert.Contains("Bearer", defaultPolicy.AuthenticationSchemes);
    }

    /// <summary>Missing, malformed, wrongly signed, and expired tokens give 401 UNAUTHORIZED.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Basic abc")]
    [InlineData("Bearer not-a-jwt")]
    [InlineData("WRONGKEY")]
    [InlineData("EXPIRED")]
    public async Task AuthorizeAsync_BadBearerToken_Returns401(string? authorization)
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var header = authorization switch
        {
            "WRONGKEY" => Bearer(householdId, key: "a-different-signing-key-that-is-long-enough-for-hmac"),
            "EXPIRED" => Bearer(householdId, expiresInSeconds: -1),
            _ => authorization,
        };

        // Act.
        var result = await RunAsync(DefaultEndpoint, header, Guid.NewGuid().ToString());

        // Assert.
        Assert.False(result.Succeeded);
        Assert.Equal(401, result.StatusCode);
        Assert.Equal(ApiErrorCodes.Unauthorized, result.Code);
    }

    /// <summary>A valid token without a householdId claim gives 401 UNAUTHORIZED.</summary>
    [Fact]
    public async Task AuthorizeAsync_TokenWithoutHouseholdClaim_Returns401()
    {
        // Arrange.
        var token = JwtTokenFactory.CreateWithoutHouseholdClaim(SigningKey, DateTime.UtcNow.AddHours(1));

        // Act.
        var result = await RunAsync(DefaultEndpoint, "Bearer " + token, Guid.NewGuid().ToString());

        // Assert.
        Assert.Equal(401, result.StatusCode);
        Assert.Equal(ApiErrorCodes.Unauthorized, result.Code);
    }

    /// <summary>A missing or invalid X-Housemate-Id header gives 401 UNAUTHORIZED.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not-a-guid")]
    public async Task AuthorizeAsync_MissingOrInvalidHousemateHeader_Returns401(string? housemateId)
    {
        // Arrange.
        var authorization = Bearer(Guid.NewGuid());

        // Act.
        var result = await RunAsync(DefaultEndpoint, authorization, housemateId);

        // Assert.
        Assert.Equal(401, result.StatusCode);
        Assert.Equal(ApiErrorCodes.Unauthorized, result.Code);
    }

    /// <summary>A guest token whose X-Housemate-Id differs from the pinned person gives 401 UNAUTHORIZED.</summary>
    [Fact]
    public async Task AuthorizeAsync_GuestWithMismatchedHeader_Returns401()
    {
        // Arrange.
        var authorization = Bearer(Guid.NewGuid(), Guid.NewGuid(), "guest");

        // Act.
        var result = await RunAsync(AllowGuestsEndpoint, authorization, Guid.NewGuid().ToString());

        // Assert.
        Assert.Equal(401, result.StatusCode);
        Assert.Equal(ApiErrorCodes.Unauthorized, result.Code);
    }

    private static string EntryPoint(Type type, string methodName) => $"{type.FullName}.{methodName}";

    private static string DefaultEndpoint => EntryPoint(typeof(AuthorizationTestFunctions), nameof(AuthorizationTestFunctions.DefaultEndpointAsync));

    private static string AllowGuestsEndpoint => EntryPoint(typeof(AuthorizationTestFunctions), nameof(AuthorizationTestFunctions.AllowGuestsEndpointAsync));

    private static string AnonymousEndpoint => EntryPoint(typeof(AuthorizationTestFunctions), nameof(AuthorizationTestFunctions.AnonymousEndpointAsync));

    private static string TestOnlyPolicyEndpoint => EntryPoint(typeof(AuthorizationTestFunctions), nameof(AuthorizationTestFunctions.TestOnlyPolicyEndpointAsync));

    private static string RoleEndpoint => EntryPoint(typeof(AuthorizationTestFunctions), nameof(AuthorizationTestFunctions.RoleEndpointAsync));

    private async Task<SessionAuthorizationResult> RunAsync(string entryPoint, string? authorization, string? housemateId)
    {
        var (result, _) = await RunWithHttpContextAsync(entryPoint, authorization, housemateId);

        return result;
    }

    private async Task<(SessionAuthorizationResult Result, HttpContext HttpContext)> RunWithHttpContextAsync(string entryPoint, string? authorization, string? housemateId)
    {
        // Each call is its own request scope, because the authentication handlers are scoped.
        using var scope = _serviceProvider.CreateScope();
        var httpContext = new DefaultHttpContext { RequestServices = scope.ServiceProvider };

        if (authorization is not null)
            httpContext.Request.Headers.Authorization = authorization;

        if (housemateId is not null)
            httpContext.Request.Headers["X-Housemate-Id"] = housemateId;

        var resolver = _serviceProvider.GetRequiredService<FunctionAuthorizationMetadataResolver>();
        var metadata = resolver.Resolve(entryPoint, entryPoint);
        var sut = scope.ServiceProvider.GetRequiredService<FunctionSessionAuthorizer>();

        var result = await sut.AuthorizeAsync(httpContext, metadata);

        return (result, httpContext);
    }

    private static string Bearer(Guid householdId, Guid? personId = null, string? role = null, string key = SigningKey, int expiresInSeconds = 3600) =>
        "Bearer " + JwtTokenFactory.Create(householdId, personId, role, key, DateTime.UtcNow.AddSeconds(expiresInSeconds));
}
