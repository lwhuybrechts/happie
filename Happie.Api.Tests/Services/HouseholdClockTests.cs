using Happie.Api.Services;

namespace Happie.Api.Tests.Services;

/// <summary>Unit tests for <see cref="HouseholdClock"/>.</summary>
public class HouseholdClockTests
{
    /// <summary>The date follows Dutch time, so it moves to the next day at local midnight, before midnight UTC, in winter and summer time.</summary>
    [Theory]
    [InlineData("2026-12-29T22:59:00Z", "2026-12-29")]
    [InlineData("2026-12-29T23:30:00Z", "2026-12-30")]
    [InlineData("2026-07-15T21:59:00Z", "2026-07-15")]
    [InlineData("2026-07-15T22:30:00Z", "2026-07-16")]
    public void GetToday_MomentAroundLocalMidnight_ReturnsDutchDate(string moment, string expectedDate)
    {
        // Arrange.
        var utcMoment = DateTimeOffset.Parse(moment);

        // Act.
        var today = HouseholdClock.GetToday(utcMoment);

        // Assert.
        Assert.Equal(DateOnly.Parse(expectedDate), today);
    }
}
