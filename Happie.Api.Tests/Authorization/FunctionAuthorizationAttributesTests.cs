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
        $"{nameof(DaysFunction)}.{nameof(DaysFunction.PostDayGuestAsync)}",
        $"{nameof(DaysFunction)}.{nameof(DaysFunction.DeleteDayGuestAsync)}",
        $"{nameof(DaysFunction)}.{nameof(DaysFunction.PutGuestChefStatusAsync)}",
        $"{nameof(DaysFunction)}.{nameof(DaysFunction.PutGuestStatusAsync)}",
        $"{nameof(GuestsFunction)}.{nameof(GuestsFunction.PutAsync)}",
        $"{nameof(HousematesFunction)}.{nameof(HousematesFunction.GetAsync)}",
        $"{nameof(NotificationPreferencesFunction)}.{nameof(NotificationPreferencesFunction.GetAsync)}",
        $"{nameof(NotificationPreferencesFunction)}.{nameof(NotificationPreferencesFunction.UpdateAsync)}",
        $"{nameof(PushFunction)}.{nameof(PushFunction.NudgeAsync)}",
        $"{nameof(PushFunction)}.{nameof(PushFunction.SubscribeAsync)}",
        $"{nameof(PushFunction)}.{nameof(PushFunction.UnsubscribeAsync)}",
    ];

    /// <summary>The guest-accessible functions declare the AllowGuests policy.</summary>
    [Fact]
    public void GuestFunctions_DeclareAllowGuests()
    {
        // Arrange.
        var methods = FunctionMethods().Where(x => GuestFunctions.Contains(ShortName(x))).ToList();

        // Act.
        var declaringMethods = methods.Where(x => Resolve(x).AuthorizeData.Any(y => y.Policy == AuthorizationPolicies.AllowGuests)).ToList();

        // Assert.
        Assert.Equal(GuestFunctions.Count, declaringMethods.Count);
    }

    /// <summary>No other function declares AllowGuests.</summary>
    [Fact]
    public void OtherFunctions_DoNotDeclareAllowGuests()
    {
        // Arrange.
        var methods = FunctionMethods().Where(x => !GuestFunctions.Contains(ShortName(x))).ToList();

        // Act.
        var declaringMethods = methods
            .Where(x => Resolve(x).AuthorizeData.Any(y => y.Policy == AuthorizationPolicies.AllowGuests))
            .Select(x => ShortName(x))
            .ToList();

        // Assert.
        Assert.Empty(declaringMethods);
    }

    /// <summary>LoginFunction is the only function that allows anonymous access.</summary>
    [Fact]
    public void LoginFunction_IsTheOnlyAnonymousFunction()
    {
        // Arrange.
        var methods = FunctionMethods().ToList();

        // Act.
        var anonymousFunctions = methods
            .Where(x => Resolve(x).AllowAnonymous)
            .Select(x => ShortName(x))
            .ToList();

        // Assert.
        Assert.Equal([$"{nameof(LoginFunction)}.{nameof(LoginFunction.Run)}"], anonymousFunctions);
    }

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
}
