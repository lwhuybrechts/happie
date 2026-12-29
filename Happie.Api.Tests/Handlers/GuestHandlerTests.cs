using Happie.Api.Domain;
using Happie.Api.Handlers;
using Happie.Api.Infrastructure.Repositories;
using Happie.Api.Results;
using Happie.Shared.Domain;
using Moq;

namespace Happie.Api.Tests.Handlers;

/// <summary>Unit tests for <see cref="GuestHandler"/>.</summary>
public class GuestHandlerTests
{
    private readonly Mock<IHousemateRepository> _housemateRepositoryMock = new();
    private readonly Mock<IHouseholdRepository> _householdRepositoryMock = new();
    private readonly Mock<IAttendanceRepository> _attendanceRepositoryMock = new();
    private readonly Mock<ICommentRepository> _commentRepositoryMock = new();
    private readonly Mock<IPushSubscriptionRepository> _pushSubscriptionRepositoryMock = new();
    private readonly Mock<INotificationPreferencesRepository> _notificationPreferencesRepositoryMock = new();
    private readonly GuestHandler _sut;

    /// <summary>Initializes a new instance of <see cref="GuestHandlerTests"/> with mocked dependencies.</summary>
    public GuestHandlerTests()
    {
        _sut = new GuestHandler(
            _housemateRepositoryMock.Object,
            _householdRepositoryMock.Object,
            _attendanceRepositoryMock.Object,
            _commentRepositoryMock.Object,
            _pushSubscriptionRepositoryMock.Object,
            _notificationPreferencesRepositoryMock.Object);
    }

    /// <summary>Only active guests are listed, ordered by sort order.</summary>
    [Fact]
    public async Task GetActiveGuestsAsync_MixedPersons_ReturnsOnlyActiveGuests()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        SetupGetAll(householdId,
            CreatePerson(householdId, "Alice", "#FF0000", PersonKind.Housemate),
            CreatePerson(householdId, "Zed", "#F06292", PersonKind.Guest, sortOrder: 1),
            CreatePerson(householdId, "Amy", "#E91E63", PersonKind.Guest, sortOrder: 0),
            CreatePerson(householdId, "Gone", "#9C27B0", PersonKind.Guest, isDeleted: true));

        // Act.
        var result = await _sut.GetActiveGuestsAsync(householdId);

        // Assert.
        Assert.Equal(["Amy", "Zed"], result.Select(x => x.Name));
    }

    /// <summary>A new guest gets the first palette color not used by any active person.</summary>
    [Fact]
    public async Task AddGuestAsync_ValidName_AssignsFirstUnusedColor()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var usedColor = HousemateColors.Palette[0];
        SetupGetAll(householdId, CreatePerson(householdId, "Alice", usedColor, PersonKind.Housemate));

        // Act.
        var result = await _sut.AddGuestAsync(householdId, "  Bob  ", null);

        // Assert.
        Assert.Equal(GuestOutcome.Success, result.Outcome);
        Assert.Equal("Bob", result.Guest!.Name);
        Assert.Equal(HousemateColors.Palette[1], result.Guest.Color);
        Assert.False(result.Guest.HasPassword);
    }

    /// <summary>Guest sort order counts guests only, not housemates.</summary>
    [Fact]
    public async Task AddGuestAsync_ExistingHousemates_StartsGuestSortOrderAtZero()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        SetupGetAll(householdId, CreatePerson(householdId, "Alice", "#FF0000", PersonKind.Housemate, sortOrder: 5));

        // Act.
        var result = await _sut.AddGuestAsync(householdId, "Bob", null);

        // Assert.
        Assert.Equal(0, result.Guest!.SortOrder);
    }

    /// <summary>Empty and whitespace-only names are rejected.</summary>
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task AddGuestAsync_InvalidName_ReturnsValidationError(string name)
    {
        // Arrange.
        var householdId = Guid.NewGuid();

        // Act.
        var result = await _sut.AddGuestAsync(householdId, name, null);

        // Assert.
        Assert.Equal(GuestOutcome.ValidationError, result.Outcome);
        _housemateRepositoryMock.Verify(x => x.UpsertAsync(It.IsAny<Housemate>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    /// <summary>A name of 51 characters is rejected and 50 is accepted.</summary>
    [Fact]
    public async Task AddGuestAsync_NameLengthBoundary_RejectsOnlyAboveFifty()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        SetupGetAll(householdId);

        // Act.
        var tooLong = await _sut.AddGuestAsync(householdId, new string('a', 51), null);
        var atLimit = await _sut.AddGuestAsync(householdId, new string('a', 50), null);

        // Assert.
        Assert.Equal(GuestOutcome.ValidationError, tooLong.Outcome);
        Assert.Equal(GuestOutcome.Success, atLimit.Outcome);
    }

    /// <summary>An 11 character password is rejected and a 12 character password is accepted and hashed.</summary>
    [Fact]
    public async Task AddGuestAsync_PasswordLengthBoundary_RejectsOnlyBelowTwelve()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        SetupGetAll(householdId);
        _householdRepositoryMock
            .Setup(x => x.GetAllAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Household>());
        Housemate? saved = null;
        _housemateRepositoryMock
            .Setup(x => x.UpsertAsync(It.IsAny<Housemate>(), It.IsAny<CancellationToken>()))
            .Callback<Housemate, CancellationToken>((x, _) => saved = x)
            .Returns(Task.CompletedTask);

        // Act.
        var tooShort = await _sut.AddGuestAsync(householdId, "Bob", new string('a', 11));
        var atLimit = await _sut.AddGuestAsync(householdId, "Bob", new string('a', 12));

        // Assert.
        Assert.Equal(GuestOutcome.ValidationError, tooShort.Outcome);
        Assert.Equal(GuestOutcome.Success, atLimit.Outcome);
        Assert.True(atLimit.Guest!.HasPassword);
        Assert.NotNull(saved!.PasswordHash);
        Assert.NotEqual(new string('a', 12), saved.PasswordHash);
        Assert.True(BCrypt.Net.BCrypt.Verify(new string('a', 12), saved.PasswordHash));
    }

    /// <summary>A password equal to a household password is rejected.</summary>
    [Fact]
    public async Task AddGuestAsync_PasswordEqualsHouseholdPassword_ReturnsValidationError()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        const string password = "household-password";
        SetupGetAll(householdId);
        _householdRepositoryMock
            .Setup(x => x.GetAllAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Household> { new(householdId, "Home", BCrypt.Net.BCrypt.HashPassword(password)) });

        // Act.
        var result = await _sut.AddGuestAsync(householdId, "Bob", password);

        // Assert.
        Assert.Equal(GuestOutcome.ValidationError, result.Outcome);
    }

    /// <summary>A password equal to the password of a guest in any household is rejected, deleted guests excluded.</summary>
    [Fact]
    public async Task AddGuestAsync_PasswordEqualsOtherGuestPassword_ReturnsValidationError()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var otherHouseholdId = Guid.NewGuid();
        const string password = "guest-password-1";
        var hash = BCrypt.Net.BCrypt.HashPassword(password);
        _householdRepositoryMock
            .Setup(x => x.GetAllAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Household>
            {
                new(householdId, "Home", BCrypt.Net.BCrypt.HashPassword("other-household-password")),
                new(otherHouseholdId, "Other", BCrypt.Net.BCrypt.HashPassword("another-household-password")),
            });
        SetupGetAll(householdId);
        SetupGetAll(otherHouseholdId, CreatePerson(otherHouseholdId, "Zoe", "#FF0000", PersonKind.Guest, passwordHash: hash));

        // Act.
        var result = await _sut.AddGuestAsync(householdId, "Bob", password);

        // Assert.
        Assert.Equal(GuestOutcome.ValidationError, result.Outcome);
    }

    /// <summary>A deleted guest's password no longer blocks reuse.</summary>
    [Fact]
    public async Task AddGuestAsync_PasswordEqualsDeletedGuestPassword_Succeeds()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        const string password = "guest-password-1";
        _householdRepositoryMock
            .Setup(x => x.GetAllAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Household> { new(householdId, "Home", BCrypt.Net.BCrypt.HashPassword("household-password")) });
        SetupGetAll(householdId, CreatePerson(householdId, "Zoe", "#FF0000", PersonKind.Guest, isDeleted: true, passwordHash: BCrypt.Net.BCrypt.HashPassword(password)));

        // Act.
        var result = await _sut.AddGuestAsync(householdId, "Bob", password);

        // Assert.
        Assert.Equal(GuestOutcome.Success, result.Outcome);
    }

    /// <summary>Changing to a color used by an active housemate returns a color conflict.</summary>
    [Fact]
    public async Task UpdateGuestAsync_ColorUsedByHousemate_ReturnsColorConflict()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var guest = CreatePerson(householdId, "Bob", "#F06292", PersonKind.Guest);
        var housemate = CreatePerson(householdId, "Alice", "#FF0000", PersonKind.Housemate);
        SetupGet(guest);
        SetupGetAll(householdId, guest, housemate);

        // Act.
        var result = await _sut.UpdateGuestAsync(householdId, guest.Id, null, "#FF0000");

        // Assert.
        Assert.Equal(GuestOutcome.ColorConflict, result.Outcome);
    }

    /// <summary>Renaming a guest trims and saves the name.</summary>
    [Fact]
    public async Task UpdateGuestAsync_ValidName_SavesTrimmedName()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var guest = CreatePerson(householdId, "Bob", "#F06292", PersonKind.Guest);
        SetupGet(guest);

        // Act.
        var result = await _sut.UpdateGuestAsync(householdId, guest.Id, "  Robert ", null);

        // Assert.
        Assert.Equal(GuestOutcome.Success, result.Outcome);
        Assert.Equal("Robert", result.Guest!.Name);
        _housemateRepositoryMock.Verify(x => x.UpsertAsync(It.Is<Housemate>(h => h.Name == "Robert"), It.IsAny<CancellationToken>()), Times.Once);
    }

    /// <summary>A housemate ID is not found through the guest update.</summary>
    [Fact]
    public async Task UpdateGuestAsync_TargetIsHousemate_ReturnsNotFound()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var housemate = CreatePerson(householdId, "Alice", "#FF0000", PersonKind.Housemate);
        SetupGet(housemate);

        // Act.
        var result = await _sut.UpdateGuestAsync(householdId, housemate.Id, "Hacked", null);

        // Assert.
        Assert.Equal(GuestOutcome.NotFound, result.Outcome);
        _housemateRepositoryMock.Verify(x => x.UpsertAsync(It.IsAny<Housemate>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    /// <summary>A color outside the palette is rejected.</summary>
    [Fact]
    public async Task UpdateGuestAsync_ColorOutsidePalette_ReturnsValidationError()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var guestId = Guid.NewGuid();

        // Act.
        var result = await _sut.UpdateGuestAsync(householdId, guestId, null, "#123456");

        // Assert.
        Assert.Equal(GuestOutcome.ValidationError, result.Outcome);
    }

    /// <summary>A guest without linked records is hard-deleted.</summary>
    [Fact]
    public async Task DeleteGuestAsync_NoLinkedRecords_HardDeletes()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var guest = CreatePerson(householdId, "Bob", "#F06292", PersonKind.Guest);
        SetupGet(guest);
        SetupLinkedRecords(householdId, attendance: [], comments: []);

        // Act.
        var outcome = await _sut.DeleteGuestAsync(householdId, guest.Id);

        // Assert.
        Assert.Equal(DeleteGuestOutcome.Success, outcome);
        _housemateRepositoryMock.Verify(x => x.DeleteAsync(householdId, guest.Id, It.IsAny<CancellationToken>()), Times.Once);
        _housemateRepositoryMock.Verify(x => x.UpsertAsync(It.IsAny<Housemate>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    /// <summary>A guest with an attendance record is soft-deleted.</summary>
    [Fact]
    public async Task DeleteGuestAsync_HasAttendance_SoftDeletes()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var guest = CreatePerson(householdId, "Bob", "#F06292", PersonKind.Guest);
        SetupGet(guest);
        SetupLinkedRecords(
            householdId,
            attendance: [new AttendanceRecord(householdId, guest.Id, new DateOnly(2026, 1, 1), AttendanceStatus.EatingIn, false, null)],
            comments: []);

        // Act.
        var outcome = await _sut.DeleteGuestAsync(householdId, guest.Id);

        // Assert.
        Assert.Equal(DeleteGuestOutcome.Success, outcome);
        _housemateRepositoryMock.Verify(x => x.UpsertAsync(It.Is<Housemate>(h => h.IsDeleted && h.Id == guest.Id), It.IsAny<CancellationToken>()), Times.Once);
        _housemateRepositoryMock.Verify(x => x.DeleteAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    /// <summary>A hard delete also removes the push subscription of the guest.</summary>
    [Fact]
    public async Task DeleteGuestAsync_NoLinkedRecords_DeletesPushSubscription()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var guest = CreatePerson(householdId, "Bob", "#F06292", PersonKind.Guest);
        SetupGet(guest);
        SetupLinkedRecords(householdId, attendance: [], comments: []);

        // Act.
        await _sut.DeleteGuestAsync(householdId, guest.Id);

        // Assert.
        _pushSubscriptionRepositoryMock.Verify(x => x.DeleteAllByPersonAsync(householdId, guest.Id, It.IsAny<CancellationToken>()), Times.Once);
    }

    /// <summary>A soft delete also removes the push subscription of the guest.</summary>
    [Fact]
    public async Task DeleteGuestAsync_HasAttendance_DeletesPushSubscription()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var guest = CreatePerson(householdId, "Bob", "#F06292", PersonKind.Guest);
        SetupGet(guest);
        SetupLinkedRecords(
            householdId,
            attendance: [new AttendanceRecord(householdId, guest.Id, new DateOnly(2026, 1, 1), AttendanceStatus.EatingIn, false, null)],
            comments: []);

        // Act.
        await _sut.DeleteGuestAsync(householdId, guest.Id);

        // Assert.
        _pushSubscriptionRepositoryMock.Verify(x => x.DeleteAllByPersonAsync(householdId, guest.Id, It.IsAny<CancellationToken>()), Times.Once);
    }

    /// <summary>A hard delete also removes the notification preferences of the guest.</summary>
    [Fact]
    public async Task DeleteGuestAsync_NoLinkedRecords_DeletesNotificationPreferences()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var guest = CreatePerson(householdId, "Bob", "#F06292", PersonKind.Guest);
        SetupGet(guest);
        SetupLinkedRecords(householdId, attendance: [], comments: []);

        // Act.
        await _sut.DeleteGuestAsync(householdId, guest.Id);

        // Assert.
        _notificationPreferencesRepositoryMock.Verify(x => x.DeleteAsync(householdId, guest.Id, It.IsAny<CancellationToken>()), Times.Once);
    }

    /// <summary>A soft delete also removes the notification preferences of the guest.</summary>
    [Fact]
    public async Task DeleteGuestAsync_HasAttendance_DeletesNotificationPreferences()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var guest = CreatePerson(householdId, "Bob", "#F06292", PersonKind.Guest);
        SetupGet(guest);
        SetupLinkedRecords(
            householdId,
            attendance: [new AttendanceRecord(householdId, guest.Id, new DateOnly(2026, 1, 1), AttendanceStatus.EatingIn, false, null)],
            comments: []);

        // Act.
        await _sut.DeleteGuestAsync(householdId, guest.Id);

        // Assert.
        _notificationPreferencesRepositoryMock.Verify(x => x.DeleteAsync(householdId, guest.Id, It.IsAny<CancellationToken>()), Times.Once);
    }

    /// <summary>An unknown guest leaves the notification preferences untouched.</summary>
    [Fact]
    public async Task DeleteGuestAsync_GuestNotFound_KeepsNotificationPreferences()
    {
        // Arrange.
        var householdId = Guid.NewGuid();

        // Act.
        await _sut.DeleteGuestAsync(householdId, Guid.NewGuid());

        // Assert.
        _notificationPreferencesRepositoryMock.Verify(x => x.DeleteAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    /// <summary>A housemate ID is not found through the guest delete.</summary>
    [Fact]
    public async Task DeleteGuestAsync_TargetIsHousemate_ReturnsNotFound()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var housemate = CreatePerson(householdId, "Alice", "#FF0000", PersonKind.Housemate);
        SetupGet(housemate);

        // Act.
        var outcome = await _sut.DeleteGuestAsync(householdId, housemate.Id);

        // Assert.
        Assert.Equal(DeleteGuestOutcome.NotFound, outcome);
        _housemateRepositoryMock.Verify(x => x.DeleteAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    /// <summary>Reordering updates guests only and ignores housemate IDs.</summary>
    [Fact]
    public async Task ReorderGuestsAsync_IncludesHousemateId_OnlyUpdatesGuests()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var first = CreatePerson(householdId, "A", "#FF0000", PersonKind.Guest, sortOrder: 0);
        var second = CreatePerson(householdId, "B", "#F06292", PersonKind.Guest, sortOrder: 1);
        var housemate = CreatePerson(householdId, "H", "#E91E63", PersonKind.Housemate, sortOrder: 7);
        SetupGetAll(householdId, first, second, housemate);

        // Act.
        await _sut.ReorderGuestsAsync(householdId, [housemate.Id, second.Id, first.Id]);

        // Assert.
        _housemateRepositoryMock.Verify(x => x.UpsertAsync(It.Is<Housemate>(h => h.Id == second.Id && h.SortOrder == 1), It.IsAny<CancellationToken>()), Times.Never);
        _housemateRepositoryMock.Verify(x => x.UpsertAsync(It.Is<Housemate>(h => h.Id == first.Id && h.SortOrder == 2), It.IsAny<CancellationToken>()), Times.Once);
        _housemateRepositoryMock.Verify(x => x.UpsertAsync(It.Is<Housemate>(h => h.Id == housemate.Id), It.IsAny<CancellationToken>()), Times.Never);
    }

    /// <summary>A valid new password is hashed and saved on the guest.</summary>
    [Fact]
    public async Task UpdateGuestPasswordAsync_ValidPassword_SavesHashedPassword()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        const string password = "new-guest-password";
        var guest = CreatePerson(householdId, "Bob", "#FF0000", PersonKind.Guest, passwordHash: BCrypt.Net.BCrypt.HashPassword("old-guest-password"));
        SetupGet(guest);
        SetupGetAll(householdId, guest);
        SetupHouseholds(householdId);
        Housemate? saved = null;
        _housemateRepositoryMock
            .Setup(x => x.UpsertAsync(It.IsAny<Housemate>(), It.IsAny<CancellationToken>()))
            .Callback<Housemate, CancellationToken>((x, _) => saved = x)
            .Returns(Task.CompletedTask);

        // Act.
        var result = await _sut.UpdateGuestPasswordAsync(householdId, guest.Id, password);

        // Assert.
        Assert.Equal(GuestOutcome.Success, result.Outcome);
        Assert.True(result.Guest!.HasPassword);
        Assert.True(BCrypt.Net.BCrypt.Verify(password, saved!.PasswordHash));
    }

    /// <summary>A guest without a password can be given one.</summary>
    [Fact]
    public async Task UpdateGuestPasswordAsync_GuestWithoutPassword_SetsPassword()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var guest = CreatePerson(householdId, "Bob", "#FF0000", PersonKind.Guest);
        SetupGet(guest);
        SetupGetAll(householdId, guest);
        SetupHouseholds(householdId);

        // Act.
        var result = await _sut.UpdateGuestPasswordAsync(householdId, guest.Id, "new-guest-password");

        // Assert.
        Assert.True(result.Guest!.HasPassword);
    }

    /// <summary>The guest's own current password may be set again.</summary>
    [Fact]
    public async Task UpdateGuestPasswordAsync_PasswordEqualsOwnPassword_Succeeds()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        const string password = "own-guest-password";
        var guest = CreatePerson(householdId, "Bob", "#FF0000", PersonKind.Guest, passwordHash: BCrypt.Net.BCrypt.HashPassword(password));
        SetupGet(guest);
        SetupGetAll(householdId, guest);
        SetupHouseholds(householdId);

        // Act.
        var result = await _sut.UpdateGuestPasswordAsync(householdId, guest.Id, password);

        // Assert.
        Assert.Equal(GuestOutcome.Success, result.Outcome);
    }

    /// <summary>A password that another guest uses is rejected and nothing is saved.</summary>
    [Fact]
    public async Task UpdateGuestPasswordAsync_PasswordEqualsOtherGuestPassword_ReturnsValidationError()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        const string password = "other-guest-password";
        var guest = CreatePerson(householdId, "Bob", "#FF0000", PersonKind.Guest);
        var otherGuest = CreatePerson(householdId, "Zoe", "#F06292", PersonKind.Guest, passwordHash: BCrypt.Net.BCrypt.HashPassword(password));
        SetupGet(guest);
        SetupGetAll(householdId, guest, otherGuest);
        SetupHouseholds(householdId);

        // Act.
        var result = await _sut.UpdateGuestPasswordAsync(householdId, guest.Id, password);

        // Assert.
        Assert.Equal(GuestOutcome.ValidationError, result.Outcome);
        _housemateRepositoryMock.Verify(x => x.UpsertAsync(It.IsAny<Housemate>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    /// <summary>A password shorter than twelve characters is rejected.</summary>
    [Fact]
    public async Task UpdateGuestPasswordAsync_PasswordTooShort_ReturnsValidationError()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var guest = CreatePerson(householdId, "Bob", "#FF0000", PersonKind.Guest);
        SetupGet(guest);

        // Act.
        var result = await _sut.UpdateGuestPasswordAsync(householdId, guest.Id, new string('a', 11));

        // Assert.
        Assert.Equal(GuestOutcome.ValidationError, result.Outcome);
    }

    /// <summary>A housemate is not a guest, so its password cannot be changed here.</summary>
    [Fact]
    public async Task UpdateGuestPasswordAsync_TargetIsHousemate_ReturnsNotFound()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var housemate = CreatePerson(householdId, "Alice", "#FF0000", PersonKind.Housemate);
        SetupGet(housemate);

        // Act.
        var result = await _sut.UpdateGuestPasswordAsync(householdId, housemate.Id, "new-guest-password");

        // Assert.
        Assert.Equal(GuestOutcome.NotFound, result.Outcome);
    }

    private void SetupHouseholds(Guid householdId) =>
        _householdRepositoryMock
            .Setup(x => x.GetAllAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Household> { new(householdId, "Home", BCrypt.Net.BCrypt.HashPassword("household-password")) });

    private void SetupGetAll(Guid householdId, params Housemate[] persons) =>
        _housemateRepositoryMock
            .Setup(x => x.GetAllAsync(householdId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(persons.ToList());

    private void SetupGet(Housemate person) =>
        _housemateRepositoryMock
            .Setup(x => x.GetAsync(person.HouseholdId, person.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(person);

    private void SetupLinkedRecords(Guid householdId, List<AttendanceRecord> attendance, List<Comment> comments)
    {
        _attendanceRepositoryMock
            .Setup(x => x.GetAllByHouseholdAsync(householdId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(attendance);
        _commentRepositoryMock
            .Setup(x => x.GetAllByHouseholdAsync(householdId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(comments);
    }

    private static Housemate CreatePerson(Guid householdId, string name, string color, PersonKind kind, bool isDeleted = false, int sortOrder = 0, string? passwordHash = null) =>
        new(Guid.NewGuid(), householdId, name, color, isDeleted, sortOrder, Kind: kind, PasswordHash: passwordHash);
}
