using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;
using Happie.Api.Services;
using Happie.Shared.Domain;

namespace Happie.Api.Tests.Services;

/// <summary>Property-based tests for <see cref="DateScopeEvaluator"/>.</summary>
public class DateScopeEvaluatorPropertyTests
{
    private static readonly DateOnly _windowStart = new(2025, 1, 1);

    private const int WindowDays = 40;

    /// <summary>
    /// For any date scope, date, and today, the date is in scope exactly when it is not before today and, for the
    /// TodayAndTomorrow scope, not after tomorrow.
    /// **Validates: Requirements 4.6, 7.4**
    /// </summary>
    // Feature: push-notification-settings, Property 1: Date scope evaluation
    [Property(MaxTest = 100)]
    public Property IsInScope_AnyScopeDateAndToday_MatchesReferenceModel()
    {
        return Prop.ForAll(
            ScenarioArb(),
            scenario =>
            {
                // Arrange.
                var expected = ReferenceIsInScope(scenario.Scope, scenario.Date, scenario.Today);

                // Act.
                var result = DateScopeEvaluator.IsInScope(scenario.Scope, scenario.Date, scenario.Today);

                // Assert.
                return (result == expected)
                    .Label($"Scope={scenario.Scope}, date={scenario.Date}, today={scenario.Today}, expected={expected}, actual={result}");
            });
    }

    private static bool ReferenceIsInScope(DateScope scope, DateOnly date, DateOnly today)
    {
        var offset = date.DayNumber - today.DayNumber;
        var notBeforeToday = offset >= 0;

        return scope == DateScope.TodayAndTomorrow
            ? notBeforeToday && offset <= 1
            : notBeforeToday;
    }

    private static Arbitrary<ScopeScenario> ScenarioArb()
    {
        // Dates come from a small window, so the date regularly lands on the boundaries around today.
        var dateGen = Gen.Choose(0, WindowDays - 1).Select(x => _windowStart.AddDays(x));

        var gen = Gen.Elements(DateScope.TodayAndTomorrow, DateScope.TodayAndFuture).SelectMany(scope =>
            dateGen.SelectMany(date =>
                dateGen.Select(today => new ScopeScenario(scope, date, today))));

        return Arb.From(gen);
    }

    private sealed record ScopeScenario(DateScope Scope, DateOnly Date, DateOnly Today);
}
