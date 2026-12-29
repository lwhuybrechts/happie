using Happie.Shared.Contracts;

namespace Happie.Web.Services.Caching;

/// <summary>
/// Result of a day plan fetch: cached data (if available) plus an optional background refresh task.
/// IsForbidden is true when the server answered 403, meaning the day is not available to this session.
/// </summary>
public record DayPlanFetchResult(
    DayPlanResponse? Data,
    bool IsColdCacheFetch,
    bool HasLoadError,
    Task? BackgroundRefreshTask,
    bool IsForbidden = false);
