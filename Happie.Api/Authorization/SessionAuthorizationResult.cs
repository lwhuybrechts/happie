namespace Happie.Api.Authorization;

/// <summary>
/// The outcome of authenticating and authorizing a function request. On success it carries the
/// resolved session identity; on failure it carries the HTTP status and error envelope values.
/// </summary>
public sealed record SessionAuthorizationResult
{
    /// <summary>True when the request is authenticated and authorized, or the function is anonymous.</summary>
    public bool Succeeded { get; init; }

    /// <summary>True when the function allows anonymous access, so no session identity was resolved.</summary>
    public bool IsAnonymous { get; init; }

    /// <summary>The HTTP status code to return on failure (401 or 403).</summary>
    public int StatusCode { get; init; }

    /// <summary>The human-readable error message on failure.</summary>
    public string Message { get; init; } = string.Empty;

    /// <summary>The machine-readable error code on failure, see <c>ApiErrorCodes</c>.</summary>
    public string Code { get; init; } = string.Empty;

    /// <summary>The authenticated household ID on success.</summary>
    public Guid HouseholdId { get; init; }

    /// <summary>The acting person ID on success (pinned person ID for guest sessions).</summary>
    public Guid ActingPersonId { get; init; }

    /// <summary>The pinned person ID from the token, when present.</summary>
    public Guid? PersonId { get; init; }

    /// <summary>The role claim from the token, when present.</summary>
    public string? Role { get; init; }

    /// <summary>Creates the result for an anonymous function: it passes without a session identity.</summary>
    public static SessionAuthorizationResult Anonymous() => new()
    {
        Succeeded = true,
        IsAnonymous = true,
    };

    /// <summary>Creates a failed result.</summary>
    public static SessionAuthorizationResult Fail(int statusCode, string message, string code) => new()
    {
        StatusCode = statusCode,
        Message = message,
        Code = code,
    };
}
