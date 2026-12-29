using ExpectedObjects;
using Happie.Api.Handlers;
using Happie.Api.Infrastructure.Repositories;
using Happie.Api.Results;
using Happie.Api.Domain;
using Happie.Shared.Contracts;
using Happie.Shared.Domain;
using Moq;

namespace Happie.Api.Tests.Handlers;

/// <summary>Unit tests for version-related edge cases in <see cref="HousemateHandler"/>.</summary>
public class HousemateHandlerVersionTests
{
    private readonly Mock<IHousemateRepository> _housemateRepositoryMock = new();
    private readonly Mock<IAttendanceRepository> _attendanceRepositoryMock = new();
    private readonly Mock<ICommentRepository> _commentRepositoryMock = new();
    private readonly HousemateHandler _sut;

    /// <summary>Initializes a new instance of <see cref="HousemateHandlerVersionTests"/> with mocked dependencies.</summary>
    public HousemateHandlerVersionTests()
    {
        _sut = new HousemateHandler(
            _housemateRepositoryMock.Object,
            _attendanceRepositoryMock.Object,
            _commentRepositoryMock.Object,
            new Mock<IPushSubscriptionRepository>().Object,
            new Mock<INotificationPreferencesRepository>().Object);
    }

    /// <summary>When the housemate does not exist, ReportVersionAsync returns NotFound.</summary>
    [Fact]
    public async Task ReportVersionAsync_NonExistentHousemate_ReturnsNotFound()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var housemateId = Guid.NewGuid();

        SetupGetHousemate(householdId, housemateId, null);

        // Act.
        var result = await _sut.ReportVersionAsync(householdId, housemateId, "2.0.0");

        // Assert.
        Assert.Equal(ReportVersionOutcome.NotFound, result.Outcome);
    }

    /// <summary>When the housemate is soft-deleted, ReportVersionAsync returns NotFound.</summary>
    [Fact]
    public async Task ReportVersionAsync_SoftDeletedHousemate_ReturnsNotFound()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var housemateId = Guid.NewGuid();

        SetupGetHousemate(householdId, housemateId, CreateHousemate(householdId, housemateId, isDeleted: true));

        // Act.
        var result = await _sut.ReportVersionAsync(householdId, housemateId, "2.0.0");

        // Assert.
        Assert.Equal(ReportVersionOutcome.NotFound, result.Outcome);
    }

    /// <summary>The handler trusts the IDs passed to it without performing its own auth logic.</summary>
    [Fact]
    public async Task ReportVersionAsync_ValidIds_DoesNotThrow()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var housemateId = Guid.NewGuid();

        SetupGetHousemate(householdId, housemateId, CreateHousemate(householdId, housemateId));

        // Act.
        var result = await _sut.ReportVersionAsync(householdId, housemateId, "2.5.1.12");

        // Assert.
        Assert.Equal(ReportVersionOutcome.Success, result.Outcome);
    }

    /// <summary>When no version is stored, the result has a null previous version and the reported version is stored.</summary>
    [Fact]
    public async Task ReportVersionAsync_NullStoredVersion_ReturnsNullPreviousVersionAndStoresReported()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var housemateId = Guid.NewGuid();
        var housemate = CreateHousemate(householdId, housemateId);

        SetupGetHousemate(householdId, housemateId, housemate);

        // Act.
        var result = await _sut.ReportVersionAsync(householdId, housemateId, "1.0.5");

        // Assert.
        new ReportVersionResult(ReportVersionOutcome.Success, null)
            .ToExpectedObject()
            .ShouldEqual(result);
        var expectedHousemate = housemate with { AppVersion = "1.0.5" };
        _housemateRepositoryMock.Verify(
            x => x.UpsertAsync(expectedHousemate, It.IsAny<CancellationToken>()),
            Times.Once);
    }

    /// <summary>When a version is stored, the result carries it and the reported version replaces it.</summary>
    [Fact]
    public async Task ReportVersionAsync_StoredVersion_ReturnsStoredVersionAndStoresReported()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var housemateId = Guid.NewGuid();
        var housemate = CreateHousemate(householdId, housemateId, appVersion: "1.0.4");

        SetupGetHousemate(householdId, housemateId, housemate);

        // Act.
        var result = await _sut.ReportVersionAsync(householdId, housemateId, "1.0.5");

        // Assert.
        new ReportVersionResult(ReportVersionOutcome.Success, "1.0.4")
            .ToExpectedObject()
            .ShouldEqual(result);
        var expectedHousemate = housemate with { AppVersion = "1.0.5" };
        _housemateRepositoryMock.Verify(
            x => x.UpsertAsync(expectedHousemate, It.IsAny<CancellationToken>()),
            Times.Once);
    }

    /// <summary>The reported version is trimmed before it is stored.</summary>
    [Fact]
    public async Task ReportVersionAsync_VersionWithSurroundingWhitespace_StoresTrimmedVersion()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var housemateId = Guid.NewGuid();
        var housemate = CreateHousemate(householdId, housemateId);

        SetupGetHousemate(householdId, housemateId, housemate);

        // Act.
        await _sut.ReportVersionAsync(householdId, housemateId, "  1.0.5 ");

        // Assert.
        var expectedHousemate = housemate with { AppVersion = "1.0.5" };
        _housemateRepositoryMock.Verify(
            x => x.UpsertAsync(expectedHousemate, It.IsAny<CancellationToken>()),
            Times.Once);
    }

    /// <summary>The local development version 1.0.0 is skipped without reading or writing the housemate.</summary>
    [Fact]
    public async Task ReportVersionAsync_DevelopmentVersion_ReturnsSkippedWithoutRepositoryCalls()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var housemateId = Guid.NewGuid();

        // Act.
        var result = await _sut.ReportVersionAsync(householdId, housemateId, " 1.0.0 ");

        // Assert.
        new ReportVersionResult(ReportVersionOutcome.Skipped, null)
            .ToExpectedObject()
            .ShouldEqual(result);
        _housemateRepositoryMock.VerifyNoOtherCalls();
    }

    /// <summary>A whitespace-only version is a validation error without repository calls.</summary>
    [Fact]
    public async Task ReportVersionAsync_WhitespaceVersion_ReturnsValidationErrorWithoutRepositoryCalls()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var housemateId = Guid.NewGuid();

        // Act.
        var result = await _sut.ReportVersionAsync(householdId, housemateId, "   ");

        // Assert.
        new ReportVersionResult(ReportVersionOutcome.ValidationError, null)
            .ToExpectedObject()
            .ShouldEqual(result);
        _housemateRepositoryMock.VerifyNoOtherCalls();
    }

    /// <summary>A guest is not a housemate, so the report returns NotFound and stores nothing.</summary>
    [Fact]
    public async Task ReportVersionAsync_Guest_ReturnsNotFoundWithoutUpsert()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var housemateId = Guid.NewGuid();
        var guest = CreateHousemate(householdId, housemateId) with { Kind = PersonKind.Guest };

        SetupGetHousemate(householdId, housemateId, guest);

        // Act.
        var result = await _sut.ReportVersionAsync(householdId, housemateId, "2.0.0");

        // Assert.
        new ReportVersionResult(ReportVersionOutcome.NotFound, null)
            .ToExpectedObject()
            .ShouldEqual(result);
        _housemateRepositoryMock.Verify(
            x => x.UpsertAsync(It.IsAny<Housemate>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    /// <summary>A new Housemate record has null AppVersion by default.</summary>
    [Fact]
    public void Housemate_NewInstance_HasNullAppVersion()
    {
        // Act.
        var housemate = new Housemate(Guid.NewGuid(), Guid.NewGuid(), "Alice", "#E91E63", false);

        // Assert.
        Assert.Null(housemate.AppVersion);
    }

    /// <summary>HousemateDto does not expose an AppVersion property.</summary>
    [Fact]
    public void HousemateDto_DoesNotExposeAppVersionField()
    {
        // Act.
        var appVersionProperty = typeof(HousemateDto).GetProperty("AppVersion");

        // Assert.
        Assert.Null(appVersionProperty);
    }

    private void SetupGetHousemate(Guid householdId, Guid housemateId, Housemate? returns)
    {
        _housemateRepositoryMock
            .Setup(x => x.GetAsync(householdId, housemateId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(returns);
    }

    private static Housemate CreateHousemate(Guid householdId, Guid housemateId, bool isDeleted = false, string? appVersion = null) =>
        new(housemateId, householdId, "Alice", HousemateColors.Palette[0], isDeleted, AppVersion: appVersion);
}
