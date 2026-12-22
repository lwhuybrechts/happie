using ExpectedObjects;
using Happie.Api.Domain;
using Happie.Api.Handlers;
using Happie.Api.Infrastructure.Repositories;
using Happie.Shared.Contracts;
using Happie.Shared.Domain;
using Moq;

namespace Happie.Api.Tests.Handlers;

/// <summary>Unit tests for the guest parts of <see cref="DayHandler.GetDayPlanAsync"/> and <see cref="DayHandler.GetCalendarAsync"/>.</summary>
public class DayHandlerGetDayPlanGuestTests
{
    private static readonly Guid HouseholdId = Guid.NewGuid();
    private static readonly DateOnly Date = new(2030, 5, 17);

    private readonly Mock<IHousemateRepository> _housemateRepositoryMock = new();
    private readonly Mock<IAttendanceRepository> _attendanceRepositoryMock = new();
    private readonly Mock<IDishRepository> _dishRepositoryMock = new();
    private readonly Mock<ICommentRepository> _commentRepositoryMock = new();
    private readonly Mock<IDayHistoryRepository> _dayHistoryRepositoryMock = new();
    private readonly Mock<ISavedDishRepository> _savedDishRepositoryMock = new();
    private readonly Mock<IDayPlanDishLinkRepository> _dayPlanDishLinkRepositoryMock = new();
    private readonly DayHandler _sut;

    /// <summary>Initializes a new instance of <see cref="DayHandlerGetDayPlanGuestTests"/> with empty repositories.</summary>
    public DayHandlerGetDayPlanGuestTests()
    {
        _dishRepositoryMock
            .Setup(x => x.GetAsync(It.IsAny<Guid>(), It.IsAny<DateOnly>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((DishRecord?)null);
        _commentRepositoryMock
            .Setup(x => x.GetByDateAsync(It.IsAny<Guid>(), It.IsAny<DateOnly>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Comment>());
        _dayHistoryRepositoryMock
            .Setup(x => x.GetByDateAsync(It.IsAny<Guid>(), It.IsAny<DateOnly>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<DayHistoryEntry>());
        _savedDishRepositoryMock
            .Setup(x => x.GetAllAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<SavedDish>());
        _dayPlanDishLinkRepositoryMock
            .Setup(x => x.GetByDateAsync(It.IsAny<Guid>(), It.IsAny<DateOnly>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<DayPlanDishLink>());

        _sut = new DayHandler(
            _housemateRepositoryMock.Object,
            _attendanceRepositoryMock.Object,
            _dishRepositoryMock.Object,
            _commentRepositoryMock.Object,
            _dayHistoryRepositoryMock.Object,
            new Mock<IPushHandler>().Object,
            _savedDishRepositoryMock.Object,
            _dayPlanDishLinkRepositoryMock.Object);
    }

    /// <summary>The housemate attendance list contains housemates only, not guests.</summary>
    [Fact]
    public async Task GetDayPlanAsync_HousemateAndGuest_AttendanceListsOnlyHousemates()
    {
        // Arrange.
        var housemate = CreatePerson("Alice", PersonKind.Housemate, 0);
        var guest = CreatePerson("Gina", PersonKind.Guest, 1);
        SetupGetAllHousemates(new List<Housemate> { housemate, guest });
        SetupGetAttendanceByDate(new List<AttendanceRecord>());

        // Act.
        var result = await _sut.GetDayPlanAsync(HouseholdId, Date);

        // Assert.
        new List<AttendanceDto> { new(housemate.Id, housemate.Name, housemate.Color, AttendanceStatus.Unknown, false) }
            .ToExpectedObject()
            .ShouldEqual(result.Attendance.ToList());
    }

    /// <summary>The guest attendance is ordered by sort order and leaves out a deleted guest.</summary>
    [Fact]
    public async Task GetDayPlanAsync_ActiveAndDeletedGuestsEatingIn_GuestAttendanceListsActiveGuestsInSortOrder()
    {
        // Arrange.
        var second = CreatePerson("Zed", PersonKind.Guest, 2);
        var first = CreatePerson("Gina", PersonKind.Guest, 1);
        var deleted = CreatePerson("Old", PersonKind.Guest, 0, isDeleted: true);
        SetupGetAllHousemates(new List<Housemate> { second, deleted, first });
        SetupGetAttendanceByDate(new List<AttendanceRecord>
        {
            new(HouseholdId, second.Id, Date, AttendanceStatus.EatingIn, false, null),
            new(HouseholdId, deleted.Id, Date, AttendanceStatus.EatingIn, false, null),
            new(HouseholdId, first.Id, Date, AttendanceStatus.EatingIn, false, null),
        });

        // Act.
        var result = await _sut.GetDayPlanAsync(HouseholdId, Date);

        // Assert.
        new List<AttendanceDto>
            {
                new(first.Id, first.Name, first.Color, AttendanceStatus.EatingIn, false),
                new(second.Id, second.Name, second.Color, AttendanceStatus.EatingIn, false),
            }
            .ToExpectedObject()
            .ShouldEqual(result.GuestAttendance!.ToList());
    }

    /// <summary>Only guests with an EatingIn record appear in the guest attendance, including their chef flag.</summary>
    [Fact]
    public async Task GetDayPlanAsync_GuestsWithAndWithoutRecord_GuestAttendanceListsAttendingGuests()
    {
        // Arrange.
        var attending = CreatePerson("Gina", PersonKind.Guest, 0);
        var notAttending = CreatePerson("Zed", PersonKind.Guest, 1);
        SetupGetAllHousemates(new List<Housemate> { attending, notAttending });
        SetupGetAttendanceByDate(new List<AttendanceRecord>
        {
            new(HouseholdId, attending.Id, Date, AttendanceStatus.EatingIn, true, null),
        });

        // Act.
        var result = await _sut.GetDayPlanAsync(HouseholdId, Date);

        // Assert.
        new List<AttendanceDto> { new(attending.Id, attending.Name, attending.Color, AttendanceStatus.EatingIn, true) }
            .ToExpectedObject()
            .ShouldEqual(result.GuestAttendance!.ToList());
    }

    /// <summary>A guest that is unsure attends the day and keeps the Unknown status.</summary>
    [Fact]
    public async Task GetDayPlanAsync_UnknownGuest_GuestAttendanceKeepsUnknownStatus()
    {
        // Arrange.
        var guest = CreatePerson("Gina", PersonKind.Guest, 0);
        SetupGetAllHousemates(new List<Housemate> { guest });
        SetupGetAttendanceByDate(new List<AttendanceRecord>
        {
            new(HouseholdId, guest.Id, Date, AttendanceStatus.Unknown, false, null),
        });

        // Act.
        var result = await _sut.GetDayPlanAsync(HouseholdId, Date);

        // Assert.
        new List<AttendanceDto> { new(guest.Id, guest.Name, guest.Color, AttendanceStatus.Unknown, false) }
            .ToExpectedObject()
            .ShouldEqual(result.GuestAttendance!.ToList());
    }

    /// <summary>The calendar shows the color of a guest that is eating in and ignores a deleted guest.</summary>
    [Fact]
    public async Task GetCalendarAsync_ActiveAndDeletedGuestEatingIn_ContainsOnlyActiveGuestColor()
    {
        // Arrange.
        var active = CreatePerson("Gina", PersonKind.Guest, 0);
        var deleted = CreatePerson("Old", PersonKind.Guest, 1, isDeleted: true);
        SetupGetAllHousemates(new List<Housemate> { active, deleted });
        _attendanceRepositoryMock
            .Setup(x => x.GetByDateRangeAsync(HouseholdId, Date, Date, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<AttendanceRecord>
            {
                new(HouseholdId, active.Id, Date, AttendanceStatus.EatingIn, false, null),
                new(HouseholdId, deleted.Id, Date, AttendanceStatus.EatingIn, false, null),
            });

        // Act.
        var result = await _sut.GetCalendarAsync(HouseholdId, Date, Date);

        // Assert.
        Assert.Equal(new[] { active.Color }, result.Days.Single().EatingInColors);
    }

    /// <summary>A history entry of a guest that left the day carries the guest's configured color.</summary>
    [Fact]
    public async Task GetDayPlanAsync_HistoryEntryOfGuestNotAttending_ContainsGuestColor()
    {
        // Arrange.
        var guest = CreatePerson("Gina", PersonKind.Guest, 1);
        SetupGetAllHousemates(new List<Housemate> { guest });
        SetupGetAttendanceByDate(new List<AttendanceRecord>());
        _dayHistoryRepositoryMock
            .Setup(x => x.GetByDateAsync(HouseholdId, Date, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<DayHistoryEntry>
            {
                new(HouseholdId, Date, DateTimeOffset.UtcNow, guest.Id, ChangeType.GuestRemoved, TranslationKeys.HistoryGuestRemoved, "{}"),
            });

        // Act.
        var result = await _sut.GetDayPlanAsync(HouseholdId, Date);

        // Assert.
        Assert.Equal(guest.Color, result.History.Single().ChangedByHousemateColor);
    }

    private void SetupGetAllHousemates(List<Housemate> returns)
    {
        _housemateRepositoryMock
            .Setup(x => x.GetAllAsync(HouseholdId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(returns);
    }

    private void SetupGetAttendanceByDate(List<AttendanceRecord> returns)
    {
        _attendanceRepositoryMock
            .Setup(x => x.GetByDateAsync(HouseholdId, Date, It.IsAny<CancellationToken>()))
            .ReturnsAsync(returns);
    }

    private static Housemate CreatePerson(string name, PersonKind kind, int sortOrder, bool isDeleted = false) =>
        new(Guid.NewGuid(), HouseholdId, name, HousemateColors.Palette[sortOrder], isDeleted, sortOrder, Kind: kind);
}
