using Happie.Api.Authorization;
using Happie.Api.Constants;
using Happie.Api.Functions;
using Happie.Api.Middleware;
using Happie.Api.Tests.Middleware;
using Happie.Shared.Contracts;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Middleware;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Moq;

namespace Happie.Api.Tests.Authorization;

/// <summary>
/// Runs <see cref="FunctionsAuthorizationMiddleware"/> through the registration of
/// <c>AddFunctionsAuthorization</c> in a container with scope validation, using the entry points of
/// the real API functions. A middleware that resolves a scoped service from the singleton scope, or
/// a registration that is missing, fails here instead of at runtime.
/// </summary>
public class FunctionsAuthorizationPipelineTests : IDisposable
{
    private const string SigningKey = "configured-signing-key-that-is-long-enough-for-hmac-sha256";

    private readonly ServiceProvider _rootProvider;
    private readonly FunctionsAuthorizationMiddleware _sut;

    /// <summary>Initializes a new instance of <see cref="FunctionsAuthorizationPipelineTests"/>.</summary>
    public FunctionsAuthorizationPipelineTests()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["JwtSigningKey"] = SigningKey })
            .Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddFunctionsAuthorization();

        // The Functions host creates the middleware once, from the root container, like this.
        services.AddSingleton<FunctionsAuthorizationMiddleware>();

        // ValidateOnBuild is left off because the Functions host supplies EndpointDataSource at runtime.
        _rootProvider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        _sut = _rootProvider.GetRequiredService<FunctionsAuthorizationMiddleware>();
    }

    /// <inheritdoc/>
    public void Dispose() => _rootProvider.Dispose();

    /// <summary>An anonymous login request passes through without a token and without session items.</summary>
    [Fact]
    public async Task Invoke_AnonymousLoginRequest_CallsNextWithoutSessionItems()
    {
        // Arrange.
        var entryPoint = EntryPoint<LoginFunction>(nameof(LoginFunction.Run));

        // Act.
        var result = await RunAsync(entryPoint, authorization: null, housemateId: null);

        // Assert.
        Assert.True(result.NextCalled);
        Assert.Null(result.ShortCircuit);
        Assert.DoesNotContain(FunctionContextKeys.HouseholdId, result.Items.Keys);
    }

    /// <summary>A request without a token to a protected function returns the 401 error envelope.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Invoke_NoToken_ReturnsUnauthorizedEnvelope(bool allowGuestsFunction)
    {
        // Arrange.
        var entryPoint = allowGuestsFunction ? AllowGuestsEndpoint : DefaultPolicyEndpoint;

        // Act.
        var result = await RunAsync(entryPoint, authorization: null, housemateId: Guid.NewGuid().ToString());

        // Assert.
        AssertErrorEnvelope(result, 401, ApiErrorCodes.Unauthorized);
    }

    /// <summary>A token signed with another key returns the 401 error envelope.</summary>
    [Fact]
    public async Task Invoke_TokenSignedWithOtherKey_ReturnsUnauthorizedEnvelope()
    {
        // Arrange.
        var token = "Bearer " + JwtTokenFactory.Create(Guid.NewGuid(), null, null, "another-signing-key-that-is-long-enough-for-hmac-sha256", DateTime.UtcNow.AddHours(1));

        // Act.
        var result = await RunAsync(DefaultPolicyEndpoint, token, Guid.NewGuid().ToString());

        // Assert.
        AssertErrorEnvelope(result, 401, ApiErrorCodes.Unauthorized);
    }

    /// <summary>A housemate token on a default-policy function reaches the function with the session items set.</summary>
    [Fact]
    public async Task Invoke_HousemateTokenOnDefaultPolicyFunction_CallsNextWithSessionItems()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var housemateId = Guid.NewGuid();

        // Act.
        var result = await RunAsync(DefaultPolicyEndpoint, CreateBearer(householdId), housemateId.ToString());

        // Assert.
        Assert.True(result.NextCalled);
        Assert.Equal(householdId, result.Items[FunctionContextKeys.HouseholdId]);
        Assert.Equal(housemateId, result.Items[FunctionContextKeys.HousemateId]);
        Assert.DoesNotContain(FunctionContextKeys.Role, result.Items.Keys);
    }

    /// <summary>A guest token on a default-policy function returns the 403 error envelope.</summary>
    [Fact]
    public async Task Invoke_GuestTokenOnDefaultPolicyFunction_ReturnsForbiddenEnvelope()
    {
        // Arrange.
        var guestId = Guid.NewGuid();
        var authorization = CreateBearer(Guid.NewGuid(), guestId, SessionClaims.GuestRoleValue);

        // Act.
        var result = await RunAsync(DefaultPolicyEndpoint, authorization, guestId.ToString());

        // Assert.
        AssertErrorEnvelope(result, 403, ApiErrorCodes.Forbidden);
    }

    /// <summary>A guest token on an AllowGuests function reaches the function with the pinned person and role items set.</summary>
    [Fact]
    public async Task Invoke_GuestTokenOnAllowGuestsFunction_CallsNextWithPinnedPersonItems()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var guestId = Guid.NewGuid();
        var authorization = CreateBearer(householdId, guestId, SessionClaims.GuestRoleValue);

        // Act.
        var result = await RunAsync(AllowGuestsEndpoint, authorization, guestId.ToString());

        // Assert.
        Assert.True(result.NextCalled);
        Assert.Equal(householdId, result.Items[FunctionContextKeys.HouseholdId]);
        Assert.Equal(guestId, result.Items[FunctionContextKeys.HousemateId]);
        Assert.Equal(guestId, result.Items[FunctionContextKeys.PersonId]);
        Assert.Equal(SessionClaims.GuestRoleValue, result.Items[FunctionContextKeys.Role]);
    }

    /// <summary>A guest token whose X-Housemate-Id differs from the pinned person returns 401.</summary>
    [Fact]
    public async Task Invoke_GuestTokenWithOtherHousemateId_ReturnsUnauthorizedEnvelope()
    {
        // Arrange.
        var guestId = Guid.NewGuid();
        var authorization = CreateBearer(Guid.NewGuid(), guestId, SessionClaims.GuestRoleValue);

        // Act.
        var result = await RunAsync(AllowGuestsEndpoint, authorization, Guid.NewGuid().ToString());

        // Assert.
        AssertErrorEnvelope(result, 401, ApiErrorCodes.Unauthorized);
    }

    private static string DefaultPolicyEndpoint => EntryPoint<DaysFunction>(nameof(DaysFunction.PutAttendanceAsync));

    private static string AllowGuestsEndpoint => EntryPoint<DaysFunction>(nameof(DaysFunction.GetAsync));

    private static string EntryPoint<T>(string methodName) => $"{typeof(T).FullName}.{methodName}";

    private static void AssertErrorEnvelope(PipelineResult result, int expectedStatusCode, string expectedCode)
    {
        Assert.False(result.NextCalled);
        Assert.NotNull(result.ShortCircuit);
        Assert.Equal(expectedStatusCode, result.ShortCircuit.StatusCode);
        Assert.Equal(expectedCode, Assert.IsType<ApiErrorResponse>(result.ShortCircuit.Value).Code);
    }

    private async Task<PipelineResult> RunAsync(string entryPoint, string? authorization, string? housemateId)
    {
        using var scope = _rootProvider.CreateScope();

        var httpContext = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
        if (authorization is not null)
            httpContext.Request.Headers.Authorization = authorization;

        if (housemateId is not null)
            httpContext.Request.Headers["X-Housemate-Id"] = housemateId;

        var items = new Dictionary<object, object> { ["HttpRequestContext"] = httpContext };
        var features = new FakeInvocationFeatures();
        var context = CreateFunctionContext(entryPoint, items, features, scope.ServiceProvider);

        var nextCalled = false;
        FunctionExecutionDelegate next = _ =>
        {
            nextCalled = true;
            return Task.CompletedTask;
        };

        await _sut.Invoke(context, next);

        return new PipelineResult(nextCalled, features.InvocationResult as ObjectResult, items);
    }

    private static FunctionContext CreateFunctionContext(string entryPoint, Dictionary<object, object> items, FakeInvocationFeatures features, IServiceProvider serviceProvider)
    {
        var functionDefinition = new Mock<FunctionDefinition>();
        functionDefinition.Setup(x => x.Id).Returns(entryPoint);
        functionDefinition.Setup(x => x.EntryPoint).Returns(entryPoint);

        var context = new Mock<FunctionContext>();
        context.Setup(x => x.Items).Returns(items);
        context.Setup(x => x.FunctionDefinition).Returns(functionDefinition.Object);
        context.Setup(x => x.InstanceServices).Returns(serviceProvider);
        context.Setup(x => x.Features).Returns(features);

        return context.Object;
    }

    private static string CreateBearer(Guid householdId, Guid? personId = null, string? role = null) =>
        "Bearer " + JwtTokenFactory.Create(householdId, personId, role, SigningKey, DateTime.UtcNow.AddHours(1));

    private sealed record PipelineResult(bool NextCalled, ObjectResult? ShortCircuit, IDictionary<object, object> Items);
}
