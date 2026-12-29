using Happie.Shared.Domain;

namespace Happie.Api.Services;

/// <summary>Decides whether a date falls inside a notification date scope.</summary>
public static class DateScopeEvaluator
{
    /// <summary>Returns true when the date is today or later and, for <see cref="DateScope.TodayAndTomorrow"/>, not after tomorrow.</summary>
    public static bool IsInScope(DateScope scope, DateOnly date, DateOnly today) =>
        scope switch
        {
            DateScope.TodayAndTomorrow => date >= today && date <= today.AddDays(1),
            DateScope.TodayAndFuture => date >= today,
            _ => throw new InvalidOperationException($"Unhandled {nameof(DateScope)}: {scope}"),
        };
}
