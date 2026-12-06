using Happie.Shared.Contracts;

namespace Happie.Api.Results;

/// <summary>Result returned by a guest add or update operation.</summary>
public record GuestResult(
    GuestOutcome Outcome,
    GuestDto? Guest = null,
    string? ErrorMessage = null
);
