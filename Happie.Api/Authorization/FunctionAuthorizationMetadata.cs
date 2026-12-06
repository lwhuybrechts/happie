using Microsoft.AspNetCore.Authorization;

namespace Happie.Api.Authorization;

/// <summary>
/// The authorization metadata declared on a function method and its class: the collected
/// <see cref="IAuthorizeData"/> (for example <c>Authorize</c> attributes) and whether an
/// <see cref="IAllowAnonymous"/> attribute is present.
/// </summary>
/// <param name="AuthorizeData">The authorization data declared at class and method level.</param>
/// <param name="AllowAnonymous">True when the function is callable without authentication.</param>
public sealed record FunctionAuthorizationMetadata(IReadOnlyList<IAuthorizeData> AuthorizeData, bool AllowAnonymous)
{
    /// <summary>
    /// The metadata of a function without any declared attributes, and the fail-closed result
    /// for functions that cannot be resolved. It leads to the default policy being applied.
    /// </summary>
    public static FunctionAuthorizationMetadata Default { get; } = new([], AllowAnonymous: false);
}
