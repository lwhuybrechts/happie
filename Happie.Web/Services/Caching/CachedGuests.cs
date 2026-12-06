namespace Happie.Web.Services.Caching;

/// <summary>Represents a cached guest list response stored in IndexedDB.</summary>
public record CachedGuests(
    string ResponseJson,
    long Timestamp);
