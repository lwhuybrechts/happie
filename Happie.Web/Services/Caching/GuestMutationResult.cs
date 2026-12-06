using Happie.Shared.Contracts;

namespace Happie.Web.Services.Caching;

/// <summary>Result of a guest create or update call: success flag, the returned guest, and the API error when the call failed.</summary>
public record GuestMutationResult(
    bool IsSuccess,
    GuestDto? Guest,
    string? ErrorCode,
    string? ErrorMessage);
