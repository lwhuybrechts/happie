using Happie.Api.Domain;
using Happie.Api.Handlers;
using Happie.Api.Infrastructure.Repositories;
using Happie.Api.Results;
using Happie.Shared.Domain;
using Moq;

namespace Happie.Api.Tests.Handlers;

/// <summary>Tests that <see cref="HousemateHandler"/> ignores guests, which share the housemate table.</summary>
public class HousemateHandlerGuestIsolationTests
{
    private readonly Mock<IHousemateRepository> _housemateRepositoryMock = new();
    private readonly HousemateHandler _sut;
    private readonly Guid _householdId = Guid.NewGuid();

    /// <summary>Initializes a new instance of <see cref="HousemateHandlerGuestIsolationTests"/> with mocked dependencies.</summary>
    public HousemateHandlerGuestIsolationTests()
    {
        _sut = new HousemateHandler(
            _housemateRepositoryMock.Object,
            new Mock<IAttendanceRepository>().Object,
            new Mock<ICommentRepository>().Object,
            new Mock<IPushSubscriptionRepository>().Object,
            new Mock<INotificationPreferencesRepository>().Object);
    }

    /// <summary>Guests are not listed as housemates.</summary>
    [Fact]
    public async Task GetActiveHousematesAsync_WithGuests_ExcludesGuests()
    {
        // Arrange.
        var housemate = new Housemate(Guid.NewGuid(), _householdId, "Alice", "#FF0000", false);
        var guest = new Housemate(Guid.NewGuid(), _householdId, "Bob", "#F06292", false, Kind: PersonKind.Guest);
        SetupAll(housemate, guest);

        // Act.
        var result = await _sut.GetActiveHousematesAsync(_householdId);

        // Assert.
        Assert.Equal([housemate.Id], result.Select(x => x.Id));
    }

    /// <summary>A new housemate's color avoids guest colors and its sort order ignores guests.</summary>
    [Fact]
    public async Task AddHousemateAsync_WithGuests_AvoidsGuestColorAndIgnoresGuestSortOrder()
    {
        // Arrange.
        var guest = new Housemate(Guid.NewGuid(), _householdId, "Bob", HousemateColors.Palette[0], false, SortOrder: 9, Kind: PersonKind.Guest);
        SetupAll(guest);

        // Act.
        var result = await _sut.AddHousemateAsync(_householdId, "Alice");

        // Assert.
        Assert.Equal(HousemateColors.Palette[1], result!.Color);
        Assert.Equal(0, result.SortOrder);
    }

    /// <summary>The housemate update cannot modify a guest.</summary>
    [Fact]
    public async Task UpdateHousemateAsync_TargetIsGuest_ReturnsNotFound()
    {
        // Arrange.
        var guest = new Housemate(Guid.NewGuid(), _householdId, "Bob", "#F06292", false, Kind: PersonKind.Guest);
        _housemateRepositoryMock.Setup(x => x.GetAsync(_householdId, guest.Id, It.IsAny<CancellationToken>())).ReturnsAsync(guest);

        // Act.
        var result = await _sut.UpdateHousemateAsync(_householdId, guest.Id, "Hacked", null);

        // Assert.
        Assert.Equal(UpdateHousemateOutcome.NotFound, result.Outcome);
    }

    /// <summary>The housemate delete cannot remove a guest.</summary>
    [Fact]
    public async Task DeleteHousemateAsync_TargetIsGuest_ReturnsNotFound()
    {
        // Arrange.
        var guest = new Housemate(Guid.NewGuid(), _householdId, "Bob", "#F06292", false, Kind: PersonKind.Guest);
        _housemateRepositoryMock.Setup(x => x.GetAsync(_householdId, guest.Id, It.IsAny<CancellationToken>())).ReturnsAsync(guest);

        // Act.
        var outcome = await _sut.DeleteHousemateAsync(_householdId, guest.Id);

        // Assert.
        Assert.Equal(DeleteHousemateOutcome.NotFound, outcome);
        _housemateRepositoryMock.Verify(x => x.DeleteAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    private void SetupAll(params Housemate[] persons) =>
        _housemateRepositoryMock
            .Setup(x => x.GetAllAsync(_householdId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(persons.ToList());
}
