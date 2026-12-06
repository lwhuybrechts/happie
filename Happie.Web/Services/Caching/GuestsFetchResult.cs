using Happie.Shared.Contracts;

namespace Happie.Web.Services.Caching;

/// <summary>Result of a guest list fetch: cached data (if available), cold cache indicator, and error flag.</summary>
public record GuestsFetchResult(
    IReadOnlyList<GuestDto>? Guests,
    bool IsColdCache,
    bool HasError);
