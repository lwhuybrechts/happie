using Happie.Api.Domain;
using Happie.Shared.Domain;

namespace Happie.Api.Results;

/// <summary>Result returned by a successful login attempt.</summary>
public record LoginResult(
    string Token,
    IReadOnlyList<Housemate> Housemates,
    // Session role: "housemate" for household logins and "guest" for guest logins.
    string Role = "housemate",
    // The logged-in guest for guest sessions, otherwise null.
    Housemate? Guest = null
);
