using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;
using Happie.Api.Handlers;
using Happie.Api.Infrastructure.Repositories;
using Happie.Api.Domain;
using Happie.Api.Results;
using Moq;

namespace Happie.Api.Tests.Handlers;

/// <summary>Property-based tests for version reporting in <see cref="HousemateHandler"/>.</summary>
public class HousemateHandlerVersionPropertyTests
{
    private readonly Mock<IHousemateRepository> _housemateRepositoryMock = new();
    private readonly Mock<IAttendanceRepository> _attendanceRepositoryMock = new();
    private readonly Mock<ICommentRepository> _commentRepositoryMock = new();
    private readonly HousemateHandler _handler;

    /// <summary>Initializes a new instance of <see cref="HousemateHandlerVersionPropertyTests"/> with mocked dependencies.</summary>
    public HousemateHandlerVersionPropertyTests()
    {
        _handler = new HousemateHandler(
            _housemateRepositoryMock.Object,
            _attendanceRepositoryMock.Object,
            _commentRepositoryMock.Object,
            new Mock<IPushSubscriptionRepository>().Object,
            new Mock<INotificationPreferencesRepository>().Object);
    }

    // Feature: version-tracking, Property 3: Invalid version strings are rejected.
    /// <summary>
    /// For any whitespace-only string, the handler returns <see cref="ReportVersionOutcome.ValidationError"/>
    /// and does not call GetAsync or UpsertAsync on the repository.
    /// Validates: Requirements 3.4
    /// </summary>
    [Property(MaxTest = 100)]
    public Property ReportVersionAsync_WhitespaceOnlyVersion_ReturnsValidationError()
    {
        return Prop.ForAll(
            WhitespaceOnlyStringArb(),
            async version =>
            {
                var householdId = Guid.NewGuid();
                var housemateId = Guid.NewGuid();

                // Act.
                var outcome = (await _handler.ReportVersionAsync(householdId, housemateId, version)).Outcome;

                // Assert outcome is ValidationError.
                var correctOutcome = (outcome == ReportVersionOutcome.ValidationError)
                    .Label($"Expected ValidationError but got {outcome} for version '{version}'");

                // Assert repository was never called.
                _housemateRepositoryMock.Verify(
                    x => x.GetAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()),
                    Times.Never);
                _housemateRepositoryMock.Verify(
                    x => x.UpsertAsync(It.IsAny<Housemate>(), It.IsAny<CancellationToken>()),
                    Times.Never);

                return correctOutcome;
            });
    }

    // Feature: whats-new, Property 7: The report returns the stored version and stores the reported one.
    /// <summary>
    /// For any stored version (or none) and any reported version other than 1.0.0, the handler returns the
    /// stored version as previous version and stores the trimmed reported version.
    /// Validates: Requirements 6.1, 6.2, 6.3
    /// </summary>
    [Property(MaxTest = 100)]
    public Property ReportVersionAsync_AnyStoredAndReportedVersion_ReturnsStoredAndStoresReported()
    {
        return Prop.ForAll(
            StoredVersionArb(),
            ReportedVersionArb(),
            async (storedVersion, reportedVersion) =>
            {
                var householdId = Guid.NewGuid();
                var housemateId = Guid.NewGuid();
                Housemate? upserted = null;

                _housemateRepositoryMock
                    .Setup(x => x.GetAsync(householdId, housemateId, It.IsAny<CancellationToken>()))
                    .ReturnsAsync(new Housemate(housemateId, householdId, "Alice", "#E91E63", false, AppVersion: storedVersion));
                _housemateRepositoryMock
                    .Setup(x => x.UpsertAsync(It.IsAny<Housemate>(), It.IsAny<CancellationToken>()))
                    .Callback<Housemate, CancellationToken>((housemate, _) => upserted = housemate)
                    .Returns(Task.CompletedTask);

                // Act.
                var result = await _handler.ReportVersionAsync(householdId, housemateId, reportedVersion);

                // Assert.
                var expectedStored = reportedVersion.Trim();

                return (result.Outcome == ReportVersionOutcome.Success
                        && result.PreviousVersion == storedVersion
                        && upserted?.AppVersion == expectedStored)
                    .Label($"Stored '{storedVersion}', reported '{reportedVersion}': got {result.Outcome}, previous '{result.PreviousVersion}', upserted '{upserted?.AppVersion}'");
            });
    }

    /// <summary>Generates a stored version that is either absent or a dotted version of 3 to 4 numeric parts.</summary>
    private static Arbitrary<string?> StoredVersionArb()
    {
        var generator = Gen.Choose(0, 4)
            .SelectMany(choice => choice == 0
                ? Gen.Constant<string?>(null)
                : VersionGen().Select(version => (string?)version));

        return Arb.From(generator);
    }

    /// <summary>Generates a reported version that is not 1.0.0 once trimmed, optionally padded with whitespace.</summary>
    private static Arbitrary<string> ReportedVersionArb()
    {
        var generator = VersionGen()
            .Where(version => version != "1.0.0")
            .SelectMany(version => Gen.Elements("", " ", "\t")
                .Select(padding => padding + version + padding));

        return Arb.From(generator);
    }

    private static Gen<string> VersionGen() =>
        Gen.Choose(3, 4)
            .SelectMany(partCount => Gen.Choose(0, 200)
                .ArrayOf(partCount)
                .Select(parts => string.Join('.', parts)));

    /// <summary>
    /// Generates whitespace-only strings of 1–10 characters using spaces, tabs, and newlines.
    /// These strings become empty after trimming, triggering the handler's validation rejection.
    /// </summary>
    private static Arbitrary<string> WhitespaceOnlyStringArb()
    {
        var generator = Gen.Choose(1, 10)
            .SelectMany(length => Gen.Elements(' ', '\t', '\n', '\r')
                .ArrayOf(length)
                .Select(characters => new string(characters)));

        return Arb.From(generator);
    }
}
