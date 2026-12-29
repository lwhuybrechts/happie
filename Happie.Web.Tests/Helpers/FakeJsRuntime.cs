using System.Text.Json;
using Microsoft.JSInterop;

namespace Happie.Web.Tests.Helpers;

/// <summary>
/// Fake <see cref="IJSRuntime"/> that returns configured results per identifier (optionally per first argument)
/// and records every invocation. Unconfigured calls return the default value. Supports result types that
/// are not nameable in a test, because a configured result is converted to the requested type through JSON.
/// </summary>
public class FakeJsRuntime : IJSRuntime
{
    private readonly Dictionary<string, object?> _results = new();

    /// <summary>Every invocation in call order, with its identifier and arguments.</summary>
    public List<(string Identifier, object?[] Arguments)> Invocations { get; } = new();

    /// <summary>Configures the result of an identifier, optionally only for calls whose first argument matches.</summary>
    public void SetResult(string identifier, object? result, string? firstArgument = null)
    {
        _results[CreateKey(identifier, firstArgument)] = result;
    }

    /// <summary>Configures an identifier to throw, optionally only for calls whose first argument matches.</summary>
    public void SetFailure(string identifier, Exception exception, string? firstArgument = null)
    {
        _results[CreateKey(identifier, firstArgument)] = exception;
    }

    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args)
    {
        var arguments = args ?? Array.Empty<object?>();
        Invocations.Add((identifier, arguments));

        var firstArgument = arguments.Length > 0 ? arguments[0]?.ToString() : null;
        if (!_results.TryGetValue(CreateKey(identifier, firstArgument), out var result)
            && !_results.TryGetValue(CreateKey(identifier, null), out result))
            return new ValueTask<TValue>(default(TValue)!);

        if (result is Exception exception)
            throw exception;

        return new ValueTask<TValue>(Convert<TValue>(result));
    }

    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args)
    {
        return InvokeAsync<TValue>(identifier, args);
    }

    private static string CreateKey(string identifier, string? firstArgument) =>
        firstArgument is null ? identifier : $"{identifier}|{firstArgument}";

    private static TValue Convert<TValue>(object? result)
    {
        if (result is null)
            return default!;

        if (result is TValue typedResult)
            return typedResult;

        var json = JsonSerializer.Serialize(result);

        return JsonSerializer.Deserialize<TValue>(json, new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
    }
}
