using System.Text.Json;
using Happie.Api.Domain;
using Happie.Api.Handlers;
using Happie.Api.Infrastructure.Repositories;
using Happie.Api.Services;
using Happie.Shared.Domain;
using Moq;

namespace Happie.Api.Tests.Handlers;

/// <summary>Unit tests for the guest day operations in <see cref="DayHandler"/>.</summary>
public class DayHandlerGuestTests
{
    private static readonly Guid HouseholdId = Guid.NewGuid();
    private static readonly DateOnly FarDate = new(2030, 5, 17);

    private readonly Mock<IHousemateRepository> _housemateRepositoryMock = new();
    private readonly Mock<IAttendanceRepository> _attendanceRepositoryMock = new();
    private readonly Mock<ICommentRepository> _commentRepositoryMock = new();
    private readonly Mock<IDayHistoryRepository> _dayHistoryRepositoryMock = new();
    private readonly Mock<IPushHandler> _pushHandlerMock = new();
    private readonly DayHandler _sut;

    /// <summary>Initializes a new instance of <see cref="DayHandlerGuestTests"/>.</summary>
    public DayHandlerGuestTests()
    {
        _sut = new DayHandler(
            _housemateRepositoryMock.Object,
            _attendanceRepositoryMock.Object,
            new Mock<IDishRepository>().Object,
            _commentRepositoryMock.Object,
            _dayHistoryRepositoryMock.Object,
            _pushHandlerMock.Object,
            new Mock<ISavedDishRepository>().Object,
            new Mock<IDayPlanDishLinkRepository>().Object);
    }

    /// <summary>Adding an active guest stores an EatingIn record and a GuestAdded history entry.</summary>
    [Fact]
    public async Task AddGuestToDayAsync_ActiveGuest_CreatesEatingInRecordAndHistory()
    {
        // Arrange.
        var guest = CreatePerson(PersonKind.Guest);
        var actingId = Guid.NewGuid();
        SetupPerson(guest);
        SetupAttendance(guest.Id, FarDate, null);

        // Act.
        var result = await _sut.AddGuestToDayAsync(HouseholdId, FarDate, guest.Id, actingId);

        // Assert.
        Assert.True(result);
        _attendanceRepositoryMock.Verify(x => x.UpsertAsync(
            It.Is<AttendanceRecord>(y => y.HousemateId == guest.Id && y.Date == FarDate && y.Status == AttendanceStatus.EatingIn && !y.IsChef),
            It.IsAny<CancellationToken>()), Times.Once);
        _dayHistoryRepositoryMock.Verify(x => x.AddAsync(
            It.Is<DayHistoryEntry>(y => y.ChangeType == ChangeType.GuestAdded && y.ChangedByHousemateId == actingId && y.TranslationKey == TranslationKeys.HistoryGuestAdded),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    /// <summary>A guest that adds itself gets the self translation key and the guest ID as name parameter.</summary>
    [Fact]
    public async Task AddGuestToDayAsync_GuestAddsItself_UsesSelfKey()
    {
        // Arrange.
        var guest = CreatePerson(PersonKind.Guest);
        SetupPerson(guest);
        SetupAttendance(guest.Id, FarDate, null);

        // Act.
        await _sut.AddGuestToDayAsync(HouseholdId, FarDate, guest.Id, guest.Id);

        // Assert.
        _dayHistoryRepositoryMock.Verify(x => x.AddAsync(
            It.Is<DayHistoryEntry>(y => y.TranslationKey == TranslationKeys.HistoryGuestAddedSelf
                && JsonSerializer.Deserialize<Dictionary<string, string>>(y.Parameters)!["name"] == guest.Id.ToString()),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    /// <summary>Adding a guest that already attends is a no-op without a history entry or notification.</summary>
    [Fact]
    public async Task AddGuestToDayAsync_AlreadyEatingIn_DoesNothing()
    {
        // Arrange.
        var guest = CreatePerson(PersonKind.Guest);
        var today = HouseholdClock.GetToday();
        SetupPerson(guest);
        SetupAttendance(guest.Id, today, new AttendanceRecord(HouseholdId, guest.Id, today, AttendanceStatus.EatingIn, true, null));

        // Act.
        var result = await _sut.AddGuestToDayAsync(HouseholdId, today, guest.Id, guest.Id);

        // Assert.
        Assert.True(result);
        _attendanceRepositoryMock.Verify(x => x.UpsertAsync(It.IsAny<AttendanceRecord>(), It.IsAny<CancellationToken>()), Times.Never);
        _dayHistoryRepositoryMock.Verify(x => x.AddAsync(It.IsAny<DayHistoryEntry>(), It.IsAny<CancellationToken>()), Times.Never);
        VerifyNotificationsSent(Times.Never());
    }

    /// <summary>A housemate and a deleted guest cannot be added as guest.</summary>
    [Theory]
    [InlineData(PersonKind.Housemate, false)]
    [InlineData(PersonKind.Guest, true)]
    public async Task AddGuestToDayAsync_NotAnActiveGuest_ReturnsFalse(PersonKind kind, bool isDeleted)
    {
        // Arrange.
        var person = CreatePerson(kind, isDeleted);
        SetupPerson(person);

        // Act.
        var result = await _sut.AddGuestToDayAsync(HouseholdId, FarDate, person.Id, person.Id);

        // Assert.
        Assert.False(result);
        _attendanceRepositoryMock.Verify(x => x.UpsertAsync(It.IsAny<AttendanceRecord>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    /// <summary>An unknown person cannot be added as guest.</summary>
    [Fact]
    public async Task AddGuestToDayAsync_UnknownPerson_ReturnsFalse()
    {
        // Arrange.
        var actingId = Guid.NewGuid();

        // Act.
        var result = await _sut.AddGuestToDayAsync(HouseholdId, FarDate, Guid.NewGuid(), actingId);

        // Assert.
        Assert.False(result);
    }

    /// <summary>Adding a guest to today or a later day sends auto-notifications with the history entry.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(30)]
    public async Task AddGuestToDayAsync_TodayOrLater_SendsNotifications(int daysFromToday)
    {
        // Arrange.
        var guest = CreatePerson(PersonKind.Guest);
        var actingId = Guid.NewGuid();
        var date = HouseholdClock.GetToday().AddDays(daysFromToday);
        SetupPerson(guest);
        SetupAttendance(guest.Id, date, null);

        // Act.
        await _sut.AddGuestToDayAsync(HouseholdId, date, guest.Id, actingId);

        // Assert.
        _pushHandlerMock.Verify(x => x.SendAutoNotificationsAsync(
            HouseholdId,
            actingId,
            date,
            TranslationKeys.HistoryGuestAdded,
            It.Is<string>(y => JsonSerializer.Deserialize<Dictionary<string, string>>(y)!["name"] == guest.Id.ToString()),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    /// <summary>Adding a guest to a day in the past sends no notifications.</summary>
    [Fact]
    public async Task AddGuestToDayAsync_Yesterday_SendsNoNotifications()
    {
        // Arrange.
        var guest = CreatePerson(PersonKind.Guest);
        var date = HouseholdClock.GetToday().AddDays(-1);
        SetupPerson(guest);
        SetupAttendance(guest.Id, date, null);

        // Act.
        await _sut.AddGuestToDayAsync(HouseholdId, date, guest.Id, guest.Id);

        // Assert.
        VerifyNotificationsSent(Times.Never());
    }

    /// <summary>Removing a guest deletes the attendance record and the comment and writes a GuestRemoved entry.</summary>
    [Fact]
    public async Task RemoveGuestFromDayAsync_AttendingGuestWithComment_DeletesBothAndWritesHistory()
    {
        // Arrange.
        var guest = CreatePerson(PersonKind.Guest);
        var actingId = Guid.NewGuid();
        SetupPerson(guest);
        SetupAttendance(guest.Id, FarDate, new AttendanceRecord(HouseholdId, guest.Id, FarDate, AttendanceStatus.EatingIn, false, null));
        SetupComment(guest.Id, FarDate, new Comment(HouseholdId, guest.Id, FarDate, "hi", null, null));

        // Act.
        var result = await _sut.RemoveGuestFromDayAsync(HouseholdId, FarDate, guest.Id, actingId);

        // Assert.
        Assert.True(result);
        _attendanceRepositoryMock.Verify(x => x.DeleteAsync(HouseholdId, FarDate, guest.Id, It.IsAny<CancellationToken>()), Times.Once);
        _commentRepositoryMock.Verify(x => x.DeleteAsync(HouseholdId, FarDate, guest.Id, It.IsAny<CancellationToken>()), Times.Once);
        _dayHistoryRepositoryMock.Verify(x => x.AddAsync(
            It.Is<DayHistoryEntry>(y => y.ChangeType == ChangeType.GuestRemoved && y.TranslationKey == TranslationKeys.HistoryGuestRemoved && y.ChangedByHousemateId == actingId),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    /// <summary>Removing a guest that has no record and no comment writes nothing and sends no notification.</summary>
    [Fact]
    public async Task RemoveGuestFromDayAsync_NothingToRemove_DoesNothing()
    {
        // Arrange.
        var guest = CreatePerson(PersonKind.Guest);
        var today = HouseholdClock.GetToday();
        SetupPerson(guest);
        SetupAttendance(guest.Id, today, null);
        SetupComment(guest.Id, today, null);

        // Act.
        var result = await _sut.RemoveGuestFromDayAsync(HouseholdId, today, guest.Id, guest.Id);

        // Assert.
        Assert.True(result);
        _attendanceRepositoryMock.Verify(x => x.DeleteAsync(It.IsAny<Guid>(), It.IsAny<DateOnly>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
        _dayHistoryRepositoryMock.Verify(x => x.AddAsync(It.IsAny<DayHistoryEntry>(), It.IsAny<CancellationToken>()), Times.Never);
        VerifyNotificationsSent(Times.Never());
    }

    /// <summary>Removing a housemate through the guest operation is rejected.</summary>
    [Fact]
    public async Task RemoveGuestFromDayAsync_Housemate_ReturnsFalse()
    {
        // Arrange.
        var housemate = CreatePerson(PersonKind.Housemate);
        SetupPerson(housemate);
        SetupAttendance(housemate.Id, FarDate, new AttendanceRecord(HouseholdId, housemate.Id, FarDate, AttendanceStatus.EatingIn, false, null));

        // Act.
        var result = await _sut.RemoveGuestFromDayAsync(HouseholdId, FarDate, housemate.Id, housemate.Id);

        // Assert.
        Assert.False(result);
        _attendanceRepositoryMock.Verify(x => x.DeleteAsync(It.IsAny<Guid>(), It.IsAny<DateOnly>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    /// <summary>Removing a guest from today or a later day sends auto-notifications with the history entry.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(30)]
    public async Task RemoveGuestFromDayAsync_TodayOrLater_SendsNotifications(int daysFromToday)
    {
        // Arrange.
        var guest = CreatePerson(PersonKind.Guest);
        var actingId = Guid.NewGuid();
        var date = HouseholdClock.GetToday().AddDays(daysFromToday);
        SetupPerson(guest);
        SetupAttendance(guest.Id, date, new AttendanceRecord(HouseholdId, guest.Id, date, AttendanceStatus.EatingIn, false, null));
        SetupComment(guest.Id, date, null);

        // Act.
        await _sut.RemoveGuestFromDayAsync(HouseholdId, date, guest.Id, actingId);

        // Assert.
        _pushHandlerMock.Verify(x => x.SendAutoNotificationsAsync(
            HouseholdId,
            actingId,
            date,
            TranslationKeys.HistoryGuestRemoved,
            It.Is<string>(y => JsonSerializer.Deserialize<Dictionary<string, string>>(y)!["name"] == guest.Id.ToString()),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    /// <summary>Removing a guest from a day in the past sends no notifications.</summary>
    [Fact]
    public async Task RemoveGuestFromDayAsync_Yesterday_SendsNoNotifications()
    {
        // Arrange.
        var guest = CreatePerson(PersonKind.Guest);
        var date = HouseholdClock.GetToday().AddDays(-1);
        SetupPerson(guest);
        SetupAttendance(guest.Id, date, new AttendanceRecord(HouseholdId, guest.Id, date, AttendanceStatus.EatingIn, false, null));
        SetupComment(guest.Id, date, null);

        // Act.
        await _sut.RemoveGuestFromDayAsync(HouseholdId, date, guest.Id, guest.Id);

        // Assert.
        VerifyNotificationsSent(Times.Never());
    }

    /// <summary>The chef toggle on an attending guest updates the flag and writes a GuestChefStatus entry.</summary>
    [Theory]
    [InlineData(true, "true")]
    [InlineData(false, "false")]
    public async Task UpsertGuestChefStatusAsync_AttendingGuest_UpdatesChefAndWritesHistory(bool isChef, string expectedEnabled)
    {
        // Arrange.
        var guest = CreatePerson(PersonKind.Guest);
        SetupPerson(guest);
        SetupAttendance(guest.Id, FarDate, new AttendanceRecord(HouseholdId, guest.Id, FarDate, AttendanceStatus.EatingIn, !isChef, null));

        // Act.
        var result = await _sut.UpsertGuestChefStatusAsync(HouseholdId, FarDate, guest.Id, isChef, guest.Id);

        // Assert.
        Assert.True(result);
        _attendanceRepositoryMock.Verify(x => x.UpsertChefStatusAsync(HouseholdId, FarDate, guest.Id, isChef, It.IsAny<CancellationToken>()), Times.Once);
        _dayHistoryRepositoryMock.Verify(x => x.AddAsync(
            It.Is<DayHistoryEntry>(y => y.ChangeType == ChangeType.GuestChefStatus
                && y.TranslationKey == TranslationKeys.HistoryChefStatusChangedSelf
                && JsonSerializer.Deserialize<Dictionary<string, string>>(y.Parameters)!["enabled"] == expectedEnabled),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    /// <summary>The chef toggle on an attending guest for today or a later day sends auto-notifications with the history entry.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(30)]
    public async Task UpsertGuestChefStatusAsync_TodayOrLater_SendsNotifications(int daysFromToday)
    {
        // Arrange.
        var guest = CreatePerson(PersonKind.Guest);
        var actingId = Guid.NewGuid();
        var date = HouseholdClock.GetToday().AddDays(daysFromToday);
        SetupPerson(guest);
        SetupAttendance(guest.Id, date, new AttendanceRecord(HouseholdId, guest.Id, date, AttendanceStatus.EatingIn, false, null));

        // Act.
        await _sut.UpsertGuestChefStatusAsync(HouseholdId, date, guest.Id, true, actingId);

        // Assert.
        _pushHandlerMock.Verify(x => x.SendAutoNotificationsAsync(
            HouseholdId,
            actingId,
            date,
            TranslationKeys.HistoryChefStatusChanged,
            It.IsAny<string>(),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    /// <summary>The chef toggle on an attending guest for a day in the past sends no notifications.</summary>
    [Fact]
    public async Task UpsertGuestChefStatusAsync_Yesterday_SendsNoNotifications()
    {
        // Arrange.
        var guest = CreatePerson(PersonKind.Guest);
        var date = HouseholdClock.GetToday().AddDays(-1);
        SetupPerson(guest);
        SetupAttendance(guest.Id, date, new AttendanceRecord(HouseholdId, guest.Id, date, AttendanceStatus.EatingIn, false, null));

        // Act.
        await _sut.UpsertGuestChefStatusAsync(HouseholdId, date, guest.Id, true, guest.Id);

        // Assert.
        VerifyNotificationsSent(Times.Never());
    }

    /// <summary>The chef toggle is rejected for a guest that does not attend.</summary>
    [Fact]
    public async Task UpsertGuestChefStatusAsync_NotAttending_ReturnsFalse()
    {
        // Arrange.
        var guest = CreatePerson(PersonKind.Guest);
        SetupPerson(guest);
        SetupAttendance(guest.Id, FarDate, new AttendanceRecord(HouseholdId, guest.Id, FarDate, AttendanceStatus.NotEatingIn, false, null));

        // Act.
        var result = await _sut.UpsertGuestChefStatusAsync(HouseholdId, FarDate, guest.Id, true, guest.Id);

        // Assert.
        Assert.False(result);
        _attendanceRepositoryMock.Verify(x => x.UpsertChefStatusAsync(It.IsAny<Guid>(), It.IsAny<DateOnly>(), It.IsAny<Guid>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    /// <summary>The chef toggle is rejected for a housemate.</summary>
    [Fact]
    public async Task UpsertGuestChefStatusAsync_Housemate_ReturnsFalse()
    {
        // Arrange.
        var housemate = CreatePerson(PersonKind.Housemate);
        SetupPerson(housemate);
        SetupAttendance(housemate.Id, FarDate, new AttendanceRecord(HouseholdId, housemate.Id, FarDate, AttendanceStatus.EatingIn, false, null));

        // Act.
        var result = await _sut.UpsertGuestChefStatusAsync(HouseholdId, FarDate, housemate.Id, true, housemate.Id);

        // Assert.
        Assert.False(result);
        _attendanceRepositoryMock.Verify(x => x.UpsertChefStatusAsync(It.IsAny<Guid>(), It.IsAny<DateOnly>(), It.IsAny<Guid>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    /// <summary>The chef toggle is accepted for a guest that is unsure.</summary>
    [Fact]
    public async Task UpsertGuestChefStatusAsync_UnknownGuest_ReturnsTrue()
    {
        // Arrange.
        var guest = CreatePerson(PersonKind.Guest);
        SetupPerson(guest);
        SetupAttendance(guest.Id, FarDate, new AttendanceRecord(HouseholdId, guest.Id, FarDate, AttendanceStatus.Unknown, false, null));

        // Act.
        var result = await _sut.UpsertGuestChefStatusAsync(HouseholdId, FarDate, guest.Id, true, guest.Id);

        // Assert.
        Assert.True(result);
    }

    /// <summary>Adding a guest that is unsure keeps the status and writes nothing.</summary>
    [Fact]
    public async Task AddGuestToDayAsync_AlreadyUnknown_DoesNothing()
    {
        // Arrange.
        var guest = CreatePerson(PersonKind.Guest);
        SetupPerson(guest);
        SetupAttendance(guest.Id, FarDate, new AttendanceRecord(HouseholdId, guest.Id, FarDate, AttendanceStatus.Unknown, false, null));

        // Act.
        var result = await _sut.AddGuestToDayAsync(HouseholdId, FarDate, guest.Id, guest.Id);

        // Assert.
        Assert.True(result);
        _attendanceRepositoryMock.Verify(x => x.UpsertAsync(It.IsAny<AttendanceRecord>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    /// <summary>Setting an attending guest to unsure stores the status, keeps the chef flag and writes an Attendance entry.</summary>
    [Fact]
    public async Task UpsertGuestStatusAsync_EatingInGuestToUnknown_StoresStatusAndWritesHistory()
    {
        // Arrange.
        var guest = CreatePerson(PersonKind.Guest);
        SetupPerson(guest);
        SetupAttendance(guest.Id, FarDate, new AttendanceRecord(HouseholdId, guest.Id, FarDate, AttendanceStatus.EatingIn, true, null));

        // Act.
        var result = await _sut.UpsertGuestStatusAsync(HouseholdId, FarDate, guest.Id, AttendanceStatus.Unknown, guest.Id);

        // Assert.
        Assert.True(result);
        _attendanceRepositoryMock.Verify(x => x.UpsertAsync(
            It.Is<AttendanceRecord>(y => y.HousemateId == guest.Id && y.Status == AttendanceStatus.Unknown && y.IsChef),
            It.IsAny<CancellationToken>()), Times.Once);
        _dayHistoryRepositoryMock.Verify(x => x.AddAsync(
            It.Is<DayHistoryEntry>(y => y.ChangeType == ChangeType.Attendance
                && y.TranslationKey == TranslationKeys.HistoryAttendanceSetSelf
                && JsonSerializer.Deserialize<Dictionary<string, string>>(y.Parameters)!["status"] == "Unknown"),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    /// <summary>A housemate that changes a guest status gets the key for changing someone else.</summary>
    [Fact]
    public async Task UpsertGuestStatusAsync_ChangedByHousemate_UsesOtherPersonKey()
    {
        // Arrange.
        var guest = CreatePerson(PersonKind.Guest);
        SetupPerson(guest);
        SetupAttendance(guest.Id, FarDate, new AttendanceRecord(HouseholdId, guest.Id, FarDate, AttendanceStatus.Unknown, false, null));

        // Act.
        await _sut.UpsertGuestStatusAsync(HouseholdId, FarDate, guest.Id, AttendanceStatus.EatingIn, Guid.NewGuid());

        // Assert.
        _dayHistoryRepositoryMock.Verify(x => x.AddAsync(
            It.Is<DayHistoryEntry>(y => y.TranslationKey == TranslationKeys.HistoryAttendanceSet),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    /// <summary>Setting the status a guest already has writes nothing.</summary>
    [Fact]
    public async Task UpsertGuestStatusAsync_SameStatus_DoesNothing()
    {
        // Arrange.
        var guest = CreatePerson(PersonKind.Guest);
        SetupPerson(guest);
        SetupAttendance(guest.Id, FarDate, new AttendanceRecord(HouseholdId, guest.Id, FarDate, AttendanceStatus.EatingIn, false, null));

        // Act.
        var result = await _sut.UpsertGuestStatusAsync(HouseholdId, FarDate, guest.Id, AttendanceStatus.EatingIn, guest.Id);

        // Assert.
        Assert.True(result);
        _attendanceRepositoryMock.Verify(x => x.UpsertAsync(It.IsAny<AttendanceRecord>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    /// <summary>Setting the status is rejected for a guest that does not attend.</summary>
    [Fact]
    public async Task UpsertGuestStatusAsync_NotAttending_ReturnsFalse()
    {
        // Arrange.
        var guest = CreatePerson(PersonKind.Guest);
        SetupPerson(guest);
        SetupAttendance(guest.Id, FarDate, null);

        // Act.
        var result = await _sut.UpsertGuestStatusAsync(HouseholdId, FarDate, guest.Id, AttendanceStatus.Unknown, guest.Id);

        // Assert.
        Assert.False(result);
        _attendanceRepositoryMock.Verify(x => x.UpsertAsync(It.IsAny<AttendanceRecord>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    /// <summary>Setting the status is rejected for a housemate.</summary>
    [Fact]
    public async Task UpsertGuestStatusAsync_Housemate_ReturnsFalse()
    {
        // Arrange.
        var housemate = CreatePerson(PersonKind.Housemate);
        SetupPerson(housemate);
        SetupAttendance(housemate.Id, FarDate, new AttendanceRecord(HouseholdId, housemate.Id, FarDate, AttendanceStatus.EatingIn, false, null));

        // Act.
        var result = await _sut.UpsertGuestStatusAsync(HouseholdId, FarDate, housemate.Id, AttendanceStatus.Unknown, housemate.Id);

        // Assert.
        Assert.False(result);
    }

    /// <summary>A guest cannot be set to not eating in, because leaving the day removes the guest.</summary>
    [Fact]
    public async Task UpsertGuestStatusAsync_NotEatingIn_Throws()
    {
        // Arrange.
        var guestId = Guid.NewGuid();

        // Act.
        var act = () => _sut.UpsertGuestStatusAsync(HouseholdId, FarDate, guestId, AttendanceStatus.NotEatingIn, guestId);

        // Assert.
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(act);
    }

    private void SetupPerson(Housemate person)
    {
        _housemateRepositoryMock
            .Setup(x => x.GetAsync(HouseholdId, person.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(person);
    }

    private void SetupAttendance(Guid personId, DateOnly date, AttendanceRecord? record)
    {
        _attendanceRepositoryMock
            .Setup(x => x.GetAsync(HouseholdId, date, personId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(record);
    }

    private void SetupComment(Guid personId, DateOnly date, Comment? comment)
    {
        _commentRepositoryMock
            .Setup(x => x.GetAsync(HouseholdId, date, personId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(comment);
    }

    private void VerifyNotificationsSent(Times times)
    {
        _pushHandlerMock.Verify(x => x.SendAutoNotificationsAsync(
            It.IsAny<Guid>(),
            It.IsAny<Guid>(),
            It.IsAny<DateOnly>(),
            It.IsAny<string>(),
            It.IsAny<string>(),
            It.IsAny<CancellationToken>()), times);
    }

    private static Housemate CreatePerson(PersonKind kind, bool isDeleted = false) =>
        new(Guid.NewGuid(), HouseholdId, "Sam", "#E91E63", isDeleted, Kind: kind);
}
