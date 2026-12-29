using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;
using Happie.Api.Authorization;
using Happie.Shared.Contracts;

namespace Happie.Api.Tests.Authorization;

// Feature: guest-past-day-access, Property 2: Guest calendar filtering
/// <summary>Property-based tests for <see cref="GuestDayAccess.FilterCalendarDays"/>.</summary>
public class GuestDayAccessPropertyTests
{
    private static readonly DateOnly _windowStart = new(2025, 1, 1);

    private const int WindowDays = 40;

    /// <summary>
    /// For any list of calendar days, earliest guest date, and set of attended dates, the result holds exactly
    /// the days on or after the earliest date or in the attended set, in the original order and with unchanged colors.
    /// **Validates: Requirements 2.1, 2.2**
    /// </summary>
    [Property(MaxTest = 100)]
    public Property FilterCalendarDays_AnyInput_ReturnsExactlyVisibleDaysInOrder()
    {
        return Prop.ForAll(
            ScenarioArb(),
            scenario =>
            {
                // Arrange.
                var expected = scenario.Days
                    .Where(x => x.Date >= scenario.EarliestDate || scenario.AttendedDates.Contains(x.Date))
                    .ToList();

                // Act.
                var result = GuestDayAccess.FilterCalendarDays(
                    scenario.Days, scenario.EarliestDate, scenario.AttendedDates);

                // Assert.
                var sameDays = result.Count == expected.Count
                    && result.Zip(expected).All(x => ReferenceEquals(x.First, x.Second));

                return sameDays
                    .Label($"Expected {expected.Count} days in the original order, got {result.Count}");
            });
    }

    private static Arbitrary<FilterScenario> ScenarioArb()
    {
        // Dates come from a small window, so earliest dates and attended dates regularly coincide with days.
        var dateGen = Gen.Choose(0, WindowDays - 1).Select(x => _windowStart.AddDays(x));
        var colorGen = Gen.Elements("#FF0000", "#00FF00", "#0000FF", "#FFFF00", "#FF00FF");
        var dayGen = dateGen.SelectMany(date =>
            Gen.Choose(0, 4).SelectMany(count =>
                Gen.ListOf(colorGen, count).Select(colors =>
                    new CalendarDayDto(date, colors.ToList()))));

        var gen = Gen.Choose(0, 15).SelectMany(dayCount =>
            Gen.ListOf(dayGen, dayCount).SelectMany(days =>
                dateGen.SelectMany(earliestDate =>
                    Gen.Choose(0, 10).SelectMany(attendedCount =>
                        Gen.ListOf(dateGen, attendedCount).Select(attended =>
                            new FilterScenario(
                                days.ToList(),
                                earliestDate,
                                attended.ToHashSet()))))));

        return Arb.From(gen);
    }

    private sealed record FilterScenario(
        IReadOnlyList<CalendarDayDto> Days,
        DateOnly EarliestDate,
        IReadOnlySet<DateOnly> AttendedDates);
}
