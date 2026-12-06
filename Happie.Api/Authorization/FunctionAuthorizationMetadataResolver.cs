using System.Collections.Concurrent;
using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Logging;

namespace Happie.Api.Authorization;

/// <summary>
/// Resolves the authorization attributes of a function lazily from its worker entry point
/// (<c>Namespace.Type.Method</c>) and caches the result per function ID. This replaces a
/// startup assembly scan: the isolated worker does not expose method attributes to middleware
/// (Azure/azure-functions-dotnet-worker#903), so the metadata is read through reflection.
/// A function that cannot be resolved fails closed: it gets the default metadata (no
/// anonymous access, default policy) and a warning is logged.
/// </summary>
public sealed class FunctionAuthorizationMetadataResolver
{
    private const BindingFlags MethodBindingFlags =
        BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

    private readonly Assembly _assembly;
    private readonly ILogger<FunctionAuthorizationMetadataResolver> _logger;
    private readonly ConcurrentDictionary<string, FunctionAuthorizationMetadata> _cache = new();

    /// <summary>Initializes a new instance that looks up functions in the worker assembly.</summary>
    public FunctionAuthorizationMetadataResolver(ILogger<FunctionAuthorizationMetadataResolver> logger)
        : this(typeof(FunctionAuthorizationMetadataResolver).Assembly, logger)
    {
    }

    /// <summary>Initializes a new instance that looks up functions in the given assembly. Exposed for unit tests.</summary>
    internal FunctionAuthorizationMetadataResolver(Assembly assembly, ILogger<FunctionAuthorizationMetadataResolver> logger)
    {
        _assembly = assembly;
        _logger = logger;
    }

    /// <summary>Returns the cached metadata for the given function, resolving it on first use.</summary>
    public FunctionAuthorizationMetadata Resolve(string functionId, string entryPoint) =>
        _cache.GetOrAdd(functionId, x => ResolveUncached(x, entryPoint));

    private FunctionAuthorizationMetadata ResolveUncached(string functionId, string entryPoint)
    {
        var separatorIndex = entryPoint?.LastIndexOf('.') ?? -1;
        if (separatorIndex <= 0 || separatorIndex == entryPoint!.Length - 1)
            return FailClosed(functionId, entryPoint);

        var type = _assembly.GetType(entryPoint[..separatorIndex], throwOnError: false);
        if (type is null)
            return FailClosed(functionId, entryPoint);

        var methodName = entryPoint[(separatorIndex + 1)..];
        var methods = type.GetMethods(MethodBindingFlags).Where(x => x.Name == methodName).ToList();
        if (methods.Count != 1)
            return FailClosed(functionId, entryPoint);

        // Class-level attributes first, then method-level, like ASP.NET Core endpoint metadata.
        var attributes = type.GetCustomAttributes(inherit: true)
            .Concat(methods[0].GetCustomAttributes(inherit: true))
            .ToList();

        return new FunctionAuthorizationMetadata(
            attributes.OfType<IAuthorizeData>().ToList(),
            attributes.OfType<IAllowAnonymous>().Any());
    }

    private FunctionAuthorizationMetadata FailClosed(string functionId, string? entryPoint)
    {
        _logger.LogWarning(
            "Could not resolve entry point '{EntryPoint}' of function '{FunctionId}'. Applying the default authorization policy.",
            entryPoint,
            functionId);

        return FunctionAuthorizationMetadata.Default;
    }
}
