using System.Reflection;
using Happie.Api.Authorization;
using Happie.Api.Functions;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging.Abstractions;

namespace Happie.Api.Tests.Authorization;

/// <summary>Verifies that the public dish endpoints do not allow guest sessions.</summary>
public class PublicDishFunctionAuthorizationTests
{
    public static TheoryData<string, string> PublicDishFunctionMethods => new()
    {
        { nameof(PublicDishesFunction), nameof(PublicDishesFunction.GetAsync) },
        { nameof(PublicDishesFunction), nameof(PublicDishesFunction.GetVariantsAsync) },
        { nameof(PublicDishesFunction), nameof(PublicDishesFunction.PostCopyAsync) },
        { nameof(SavedDishesFunction), nameof(SavedDishesFunction.PatchPublishAsync) },
        { nameof(SavedDishesFunction), nameof(SavedDishesFunction.PostDuplicateAsync) },
        { nameof(SavedDishesFunction), nameof(SavedDishesFunction.PostReplaceAsync) },
        { nameof(SavedDishesFunction), nameof(SavedDishesFunction.GetVariantsAsync) },
    };

    [Theory]
    [MemberData(nameof(PublicDishFunctionMethods))]
    public void Resolve_PublicDishFunction_DoesNotDeclareAllowGuests(string typeName, string methodName)
    {
        // Arrange.
        var method = FindMethod(typeName, methodName);

        // Act.
        var metadata = Resolve(method);

        // Assert.
        Assert.DoesNotContain(metadata.AuthorizeData, x => x.Policy == AuthorizationPolicies.AllowGuests);
    }

    [Theory]
    [MemberData(nameof(PublicDishFunctionMethods))]
    public void Resolve_PublicDishFunction_DoesNotAllowAnonymous(string typeName, string methodName)
    {
        // Arrange.
        var method = FindMethod(typeName, methodName);

        // Act.
        var metadata = Resolve(method);

        // Assert.
        Assert.False(metadata.AllowAnonymous);
    }

    private static MethodInfo FindMethod(string typeName, string methodName)
    {
        var type = typeof(PublicDishesFunction).Assembly.GetTypes().Single(x => x.Name == typeName);
        var method = type.GetMethod(methodName)!;

        // Guards against a method that stops being an Azure Function.
        Assert.NotNull(method.GetCustomAttribute<FunctionAttribute>());
        return method;
    }

    private static FunctionAuthorizationMetadata Resolve(MethodInfo method)
    {
        var resolver = new FunctionAuthorizationMetadataResolver(NullLogger<FunctionAuthorizationMetadataResolver>.Instance);
        var entryPoint = $"{method.DeclaringType!.FullName}.{method.Name}";

        return resolver.Resolve(entryPoint, entryPoint);
    }
}
