namespace Happie.Api.IntegrationTests.Guests;

/// <summary>A function method with the HTTP route and method it is triggered by, and its worker entry point.</summary>
/// <param name="EntryPoint">The worker entry point, <c>Namespace.Type.Method</c>.</param>
/// <param name="HttpMethod">The HTTP method of the trigger.</param>
/// <param name="Route">The route of the trigger.</param>
/// <param name="DeclaresAllowGuests">True when the method declares the <c>AllowGuests</c> policy.</param>
/// <param name="AllowsAnonymous">True when the method or its class allows anonymous access.</param>
internal sealed record GuestAccessEndpoint(
    string EntryPoint,
    string HttpMethod,
    string Route,
    bool DeclaresAllowGuests,
    bool AllowsAnonymous)
{
    /// <inheritdoc/>
    public override string ToString() => $"{HttpMethod.ToUpperInvariant()} /api/{Route} ({EntryPoint})";
}
