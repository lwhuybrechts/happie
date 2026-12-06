using Happie.Api.Domain;
using Happie.Api.Handlers;
using Happie.Shared.Domain;

namespace Happie.Api.Tests.Handlers;

/// <summary>Unit tests for <see cref="StatisticsPersonFilter"/>.</summary>
public class StatisticsPersonFilterTests
{
    private static readonly Guid HouseholdId = Guid.NewGuid();
    private static readonly DateOnly From = new(2025, 3, 1);
    private static readonly DateOnly To = new(2025, 3, 31);

    /// <summary>A guest with attendance inside the range is visible.</summary>
    [Fact]
    public void GetVisiblePersons_GuestWithAttendanceInRange_IncludesGuest()
    {
        // Arrange.
        var guest = CreatePerson(PersonKind.Guest, false);

        // Act.
        var result = StatisticsPersonFilter.GetVisiblePersons([guest], [CreateAttendance(guest.Id, From)], From, To);

        // Assert.
        Assert.Equal([guest.Id], result.Select(x => x.Id));
    }

    /// <summary>A guest whose only attendance lies outside the range is hidden.</summary>
    [Fact]
    public void GetVisiblePersons_GuestWithAttendanceOutsideRange_ExcludesGuest()
    {
        // Arrange.
        var guest = CreatePerson(PersonKind.Guest, false);

        // Act.
        var result = StatisticsPersonFilter.GetVisiblePersons([guest], [CreateAttendance(guest.Id, To.AddDays(1))], From, To);

        // Assert.
        Assert.Empty(result);
    }

    /// <summary>A guest without any attendance is hidden.</summary>
    [Fact]
    public void GetVisiblePersons_GuestWithoutAttendance_ExcludesGuest()
    {
        // Arrange.
        var guest = CreatePerson(PersonKind.Guest, false);

        // Act.
        var result = StatisticsPersonFilter.GetVisiblePersons([guest], [], From, To);

        // Assert.
        Assert.Empty(result);
    }

    /// <summary>A deleted guest is hidden even with attendance inside the range.</summary>
    [Fact]
    public void GetVisiblePersons_DeletedGuestWithAttendanceInRange_ExcludesGuest()
    {
        // Arrange.
        var guest = CreatePerson(PersonKind.Guest, true);

        // Act.
        var result = StatisticsPersonFilter.GetVisiblePersons([guest], [CreateAttendance(guest.Id, From)], From, To);

        // Assert.
        Assert.Empty(result);
    }

    /// <summary>An active housemate stays visible without attendance, a deleted housemate does not.</summary>
    [Fact]
    public void GetVisiblePersons_HousematesWithoutAttendance_IncludesOnlyActiveHousemate()
    {
        // Arrange.
        var activeHousemate = CreatePerson(PersonKind.Housemate, false);
        var deletedHousemate = CreatePerson(PersonKind.Housemate, true);

        // Act.
        var result = StatisticsPersonFilter.GetVisiblePersons([activeHousemate, deletedHousemate], [], From, To);

        // Assert.
        Assert.Equal([activeHousemate.Id], result.Select(x => x.Id));
    }

    private static Housemate CreatePerson(PersonKind kind, bool isDeleted) =>
        new(Guid.NewGuid(), HouseholdId, "Person", HousemateColors.Palette[0], isDeleted, Kind: kind);

    private static AttendanceRecord CreateAttendance(Guid personId, DateOnly date) =>
        new(HouseholdId, personId, date, AttendanceStatus.EatingIn, false, null);
}
