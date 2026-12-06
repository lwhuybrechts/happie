using System.Reflection;
using Happie.Api.Authorization;
using Happie.Api.Functions;
using Happie.Api.Middleware;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging.Abstractions;

namespace Happie.Api.Tests.Authorization;

/// <summary>Verifies the authorization attributes declared on the real API functions.</summary>
public class FunctionAuthorizationAttributesTests
{
    private static readonly HashSet<string> GuestFunctions =
    [
        $"{nameof(DaysFunction)}.{nameof(DaysFunction.GetAsync)}",
        $"{nameof(DaysFunction)}.{nameof(DaysFunction.GetCalendarAsync)}",
        $"{nameof(DaysFunction)}.{nameof(DaysFunction.PutCommentAsync)}",
        $"{nameof(DaysFunction)}.{nameof(DaysFunction.DeleteCommentAsync)}",
        $"{nameof(HousematesFunction)}.{nameof(HousematesFunction.GetAsync)}",
        $"{nameof(PushFunction)}.{nameof(PushFunction.NudgeAsync)}",
        $"{nameof(PushFunction)}.{nameof(PushFunction.SubscribeAsync)}",
    ];

    private static IEnumerable<MethodInfo> FunctionMethods() =>
        typeof(FunctionsAuthorizationMiddleware).Assembly
            .GetTypes()
            .SelectMany(x => x.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly))
            .Where(x => x.GetCustomAttribute<FunctionAttribute>() is not null);

    private static FunctionAuthorizationMetadata Resolve(MethodInfo method)
    {
        var resolver = new FunctionAuthorizationMetadataResolver(NullLogger<FunctionAuthorizationMetadataResolver>.Instance);
        var entryPoint = $"{method.DeclaringType!.FullName}.{method.Name}";

        return resolver.Resolve(entryPoint, entryPoint);
    }

    private static string ShortName(MethodInfo method) => $"{method.DeclaringType!.Name}.{method.Name}";

    /// <summary>The seven guest-accessible functions declare the AllowGuests policy.</summary>
    [Fact]
    public void GuestFunctions_DeclareAllowGuests()
    {
        // Arrange.
        var methods = FunctionMethods().Where(x => GuestFunctions.Contains(ShortName(x))).ToList();

        // Act and assert.
        Assert.Equal(GuestFunctions.Count, methods.Count);
        Assert.All(methods, x => Assert.Contains(Resolve(x).AuthorizeData, y => y.Policy == AuthorizationPolicies.AllowGuests));
    }

    /// <summary>No other function declares AllowGuests.</summary>
    [Fact]
    public void OtherFunctions_DoNotDeclareAllowGuests()
    {
        // Arrange.
        var methods = FunctionMethods().Where(x => !GuestFunctions.Contains(ShortName(x))).ToList();

        // Act and assert.
        Assert.NotEmpty(methods);
        Assert.All(methods, x => Assert.DoesNotContain(Resolve(x).AuthorizeData, y => y.Policy == AuthorizationPolicies.AllowGuests));
    }

    /// <summary>LoginFunction is the only function that allows anonymous access.</summary>
    [Fact]
    public void LoginFunction_IsTheOnlyAnonymousFunction()
    {
        // Arrange.
        var anonymousFunctions = FunctionMethods()
            .Where(x => Resolve(x).AllowAnonymous)
            .Select(x => ShortName(x))
            .ToList();

        // Act and assert.
        Assert.Equal([$"{nameof(LoginFunction)}.{nameof(LoginFunction.Run)}"], anonymousFunctions);
    }
}
