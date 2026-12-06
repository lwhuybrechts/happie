using System.Collections;
using System.Reflection;
using Microsoft.Azure.Functions.Worker;

namespace Happie.Api.Tests.Authorization;

/// <summary>
/// Test fake for the invocation features of a <see cref="FunctionContext"/>. The worker keeps the
/// invocation result in an internal feature interface, so this fake creates a proxy for it by
/// reflection and exposes the stored result.
/// </summary>
internal sealed class FakeInvocationFeatures : IInvocationFeatures
{
    private const string BindingsFeatureTypeName = "Microsoft.Azure.Functions.Worker.Context.Features.IFunctionBindingsFeature";

    private readonly Type _bindingsFeatureType;
    private readonly BindingsFeatureProxy _bindingsFeature;
    private readonly object _bindingsFeatureProxy;

    /// <summary>Initializes a new instance of <see cref="FakeInvocationFeatures"/>.</summary>
    public FakeInvocationFeatures()
    {
        _bindingsFeatureType = typeof(FunctionContext).Assembly.GetType(BindingsFeatureTypeName, throwOnError: true)!;

        var createMethod = typeof(DispatchProxy)
            .GetMethods()
            .Single(x => x.Name == nameof(DispatchProxy.Create) && x.GetGenericArguments().Length == 2)
            .MakeGenericMethod(_bindingsFeatureType, typeof(BindingsFeatureProxy));

        _bindingsFeatureProxy = createMethod.Invoke(null, null)!;
        _bindingsFeature = (BindingsFeatureProxy)_bindingsFeatureProxy;
    }

    /// <summary>The value the middleware stored as invocation result, or null.</summary>
    public object? InvocationResult => _bindingsFeature.InvocationResult;

    /// <inheritdoc/>
    public T? Get<T>() =>
        typeof(T) == _bindingsFeatureType ? (T)_bindingsFeatureProxy : default;

    /// <inheritdoc/>
    public void Set<T>(T instance)
    {
    }

    /// <inheritdoc/>
    public IEnumerator<KeyValuePair<Type, object?>> GetEnumerator() =>
        new List<KeyValuePair<Type, object?>> { new(_bindingsFeatureType, _bindingsFeatureProxy) }.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    /// <summary>Proxy implementation of the internal bindings feature that only keeps the invocation result.</summary>
    public class BindingsFeatureProxy : DispatchProxy
    {
        /// <summary>The stored invocation result.</summary>
        public object? InvocationResult { get; private set; }

        /// <inheritdoc/>
        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            if (targetMethod?.Name == "set_InvocationResult")
                InvocationResult = args![0];
            else if (targetMethod?.Name == "get_InvocationResult")
                return InvocationResult;

            return null;
        }
    }
}
