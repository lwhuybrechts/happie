using System.Reflection;
using System.Security.Claims;
using System.Text;
using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;
using Happie.Api.Authorization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Happie.Api.IntegrationTests.Guests;

/// <summary>
/// Property-based tests for the guest access policy. They run every function of the API assembly through the real
/// resolver, policy provider, and policy evaluator registered by <c>AddFunctionsAuthorization</c>.
/// </summary>
public class GuestAccessPolicyPropertyTests
{
    private const string SigningKey = "integration-test-signing-key-that-is-long-enough-for-hmac-sha256";

    private static readonly IReadOnlyList<GuestAccessEndpoint> Endpoints = DiscoverEndpoints();

    private readonly ServiceProvider _serviceProvider;
    private readonly FunctionAuthorizationMetadataResolver _resolver = new(NullLogger<FunctionAuthorizationMetadataResolver>.Instance);

    /// <summary>Initializes a new instance of <see cref="GuestAccessPolicyPropertyTests"/> with the real authorization registration.</summary>
    public GuestAccessPolicyPropertyTests()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["JwtSigningKey"] = SigningKey })
            .Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddFunctionsAuthorization();

        _serviceProvider = services.BuildServiceProvider();
    }

    /// <summary>The discovery finds both guest-accessible and guest-denied endpoints, so the properties are not vacuous.</summary>
    [Fact]
    public void DiscoverEndpoints_ApiAssembly_FindsAcceptedAndRejectedEndpoints()
    {
        // Arrange.
        var authenticatedEndpoints = Endpoints.Where(x => !x.AllowsAnonymous).ToList();

        // Act.
        var acceptedCount = authenticatedEndpoints.Count(x => x.DeclaresAllowGuests);
        var rejectedCount = authenticatedEndpoints.Count(x => !x.DeclaresAllowGuests);

        // Assert.
        Assert.True(acceptedCount > 0 && rejectedCount > 0, $"Expected both accepted and rejected endpoints, got {acceptedCount} and {rejectedCount}.");
    }

    // Feature: happie, Property 4 (guest-attendance): Guest access policy completeness
    /// <summary>
    /// For every generated (route, method) pair of the API, a guest token is accepted if and only if the function
    /// method declares the AllowGuests policy. Every other pair is rejected with 403, and a housemate token passes
    /// on every authenticated pair.
    /// Validates: Requirements 4.7, 4.8, 4.9, 4.10, 4.13, 4.14
    /// </summary>
    [Property(MaxTest = 200)]
    public Property AuthorizeAsync_GuestTokenOnAnyEndpoint_AcceptedOnlyWhenAllowGuestsDeclared()
    {
        var authenticatedEndpoints = Endpoints.Where(x => !x.AllowsAnonymous).ToList();

        return Prop.ForAll(
            Arb.From(Gen.Elements(authenticatedEndpoints.ToArray())),
            async endpoint =>
            {
                // Arrange.
                var householdId = Guid.NewGuid();
                var guestId = Guid.NewGuid();
                var housemateId = Guid.NewGuid();

                // Act.
                var guestResult = await AuthorizeAsync(endpoint, CreateToken(householdId, guestId, "guest"), guestId);
                var housemateResult = await AuthorizeAsync(endpoint, CreateToken(householdId, null, null), housemateId);

                // Assert.
                var guestAsExpected = endpoint.DeclaresAllowGuests
                    ? guestResult.Succeeded && guestResult.PersonId == guestId
                    : !guestResult.Succeeded && guestResult.StatusCode == 403;

                return (guestAsExpected && housemateResult.Succeeded)
                    .Label($"{endpoint}: declares AllowGuests {endpoint.DeclaresAllowGuests}, guest result succeeded {guestResult.Succeeded} (status {guestResult.StatusCode}), housemate succeeded {housemateResult.Succeeded}");
            });
    }

    private async Task<SessionAuthorizationResult> AuthorizeAsync(GuestAccessEndpoint endpoint, string token, Guid personId)
    {
        // Each call is its own request scope, because the authentication handlers are scoped.
        using var scope = _serviceProvider.CreateScope();
        var httpContext = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
        httpContext.Request.Headers.Authorization = "Bearer " + token;
        httpContext.Request.Headers["X-Housemate-Id"] = personId.ToString();

        var metadata = _resolver.Resolve(endpoint.EntryPoint, endpoint.EntryPoint);
        var sut = scope.ServiceProvider.GetRequiredService<FunctionSessionAuthorizer>();

        return await sut.AuthorizeAsync(httpContext, metadata);
    }

    private static List<GuestAccessEndpoint> DiscoverEndpoints()
    {
        const BindingFlags bindingFlags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

        var endpoints = new List<GuestAccessEndpoint>();
        foreach (var type in typeof(FunctionAuthorizationMetadataResolver).Assembly.GetTypes())
        {
            foreach (var method in type.GetMethods(bindingFlags).Where(x => x.GetCustomAttribute<FunctionAttribute>() is not null))
            {
                var trigger = method.GetParameters()
                    .Select(x => x.GetCustomAttribute<HttpTriggerAttribute>())
                    .FirstOrDefault(x => x is not null);
                if (trigger is null)
                    continue;

                // Oracle: read the attributes directly, independent of the resolver under test.
                var attributes = type.GetCustomAttributes(inherit: true).Concat(method.GetCustomAttributes(inherit: true)).ToList();
                var declaresAllowGuests = attributes.OfType<IAuthorizeData>().Any(x => x.Policy == AuthorizationPolicies.AllowGuests);
                var allowsAnonymous = attributes.OfType<IAllowAnonymous>().Any();
                var httpMethods = trigger.Methods is { Length: > 0 } ? trigger.Methods : ["any"];

                foreach (var httpMethod in httpMethods)
                    endpoints.Add(new GuestAccessEndpoint($"{type.FullName}.{method.Name}", httpMethod, trigger.Route ?? string.Empty, declaresAllowGuests, allowsAnonymous));
            }
        }

        return endpoints;
    }

    private static string CreateToken(Guid householdId, Guid? personId, string? role)
    {
        var claims = new List<Claim> { new(SessionClaims.HouseholdIdClaim, householdId.ToString()) };
        if (personId.HasValue)
            claims.Add(new Claim(SessionClaims.PersonIdClaim, personId.Value.ToString()));

        if (role is not null)
            claims.Add(new Claim(SessionClaims.RoleClaim, role));

        var descriptor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(claims),
            Expires = DateTime.UtcNow.AddHours(1),
            SigningCredentials = new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(SigningKey)), SecurityAlgorithms.HmacSha256),
        };

        return new JsonWebTokenHandler().CreateToken(descriptor);
    }
}
