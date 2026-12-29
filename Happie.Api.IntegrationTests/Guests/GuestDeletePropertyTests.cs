using Azure.Data.Tables;
using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;
using Happie.Api.Domain;
using Happie.Api.Handlers;
using Happie.Api.Infrastructure;
using Happie.Api.Infrastructure.Mappers;
using Happie.Api.Infrastructure.Repositories;
using Happie.Api.IntegrationTests.Infrastructure;
using Happie.Api.Results;
using Happie.Shared.Domain;

namespace Happie.Api.IntegrationTests.Guests;

/// <summary>Property-based tests for the hard and soft delete of guests.</summary>
public class GuestDeletePropertyTests
{
    private static readonly DateOnly Date = new(2030, 5, 17);

    private readonly IHousemateRepository _housemateRepository;
    private readonly IAttendanceRepository _attendanceRepository;
    private readonly ICommentRepository _commentRepository;
    private readonly GuestHandler _sut;

    /// <summary>Initializes a new instance of <see cref="GuestDeletePropertyTests"/> and truncates all relevant tables.</summary>
    public GuestDeletePropertyTests()
    {
        var connectionString = Environment.GetEnvironmentVariable("AZURE_STORAGE_CONNECTION_STRING")
            ?? "UseDevelopmentStorage=true";

        var tableServiceClient = new TableServiceClient(connectionString);

        TableHelper.TruncateTable(tableServiceClient, "Housemates");
        TableHelper.TruncateTable(tableServiceClient, "Households");
        TableHelper.TruncateTable(tableServiceClient, "AttendanceRecords");
        TableHelper.TruncateTable(tableServiceClient, "Comments");

        var storageClient = new TableStorageClient(tableServiceClient);
        _housemateRepository = new HousemateRepository(storageClient, new HousemateMapper());
        _attendanceRepository = new AttendanceRepository(storageClient, new AttendanceRecordMapper());
        _commentRepository = new CommentRepository(storageClient, new CommentMapper());

        _sut = new GuestHandler(
            _housemateRepository,
            new HouseholdRepository(storageClient, new HouseholdMapper()),
            _attendanceRepository,
            _commentRepository,
            new PushSubscriptionRepository(storageClient, new PushSubscriptionMapper()),
            new NotificationPreferencesRepository(storageClient, new NotificationPreferencesMapper()));
    }

    // Feature: happie, Property 8 (guest-attendance): Delete branching
    /// <summary>
    /// A guest with at least one linked attendance record or comment is soft-deleted (the person stays stored, flagged
    /// as deleted). A guest with none is hard-deleted (the person is gone). In both cases the guest is absent from the
    /// active guest list and a second delete reports not found. Other active guests are unaffected.
    /// Validates: Requirements 2.3, 2.4, 2.5
    /// </summary>
    [Property(MaxTest = 100)]
    public Property DeleteGuestAsync_AnyLinkedRecords_SoftDeletesOnlyWhenLinkedAndExcludesFromActiveList()
    {
        return Prop.ForAll(
            Arb.From(Gen.Elements(true, false).SelectMany(hasAttendance =>
                Gen.Elements(true, false).SelectMany(hasComment =>
                    Gen.Choose(0, 3).Select(otherGuestCount => (HasAttendance: hasAttendance, HasComment: hasComment, OtherGuestCount: otherGuestCount))))),
            async scenario =>
            {
                // Arrange.
                var householdId = Guid.NewGuid();
                var guest = await CreateGuestAsync(householdId, "Deleted guest", 0);
                var otherGuestIds = new List<Guid>();
                for (var index = 0; index < scenario.OtherGuestCount; index++)
                    otherGuestIds.Add((await CreateGuestAsync(householdId, "Other guest " + index, index + 1)).Id);

                if (scenario.HasAttendance)
                    await _attendanceRepository.UpsertAsync(new AttendanceRecord(householdId, guest.Id, Date, AttendanceStatus.EatingIn, false, null));

                if (scenario.HasComment)
                    await _commentRepository.UpsertAsync(new Comment(householdId, guest.Id, Date, "Comment", null, null));

                var hasLinkedRecords = scenario.HasAttendance || scenario.HasComment;

                // Act.
                var outcome = await _sut.DeleteGuestAsync(householdId, guest.Id);
                var stored = await _housemateRepository.GetAsync(householdId, guest.Id);
                var activeGuests = await _sut.GetActiveGuestsAsync(householdId);
                var secondOutcome = await _sut.DeleteGuestAsync(householdId, guest.Id);

                // Assert.
                var storedAsExpected = hasLinkedRecords
                    ? stored is { IsDeleted: true }
                    : stored is null;
                var activeGuestsAsExpected = activeGuests.All(x => x.Id != guest.Id)
                    && activeGuests.Select(x => x.Id).Order().SequenceEqual(otherGuestIds.Order());

                return (outcome == DeleteGuestOutcome.Success
                        && storedAsExpected
                        && activeGuestsAsExpected
                        && secondOutcome == DeleteGuestOutcome.NotFound)
                    .Label($"Attendance {scenario.HasAttendance}, comment {scenario.HasComment}: outcome {outcome}, stored {(stored is null ? "absent" : $"deleted={stored.IsDeleted}")}, active guests {activeGuests.Count}, second outcome {secondOutcome}");
            });
    }

    private async Task<Housemate> CreateGuestAsync(Guid householdId, string name, int colorIndex)
    {
        var guest = new Housemate(Guid.NewGuid(), householdId, name, HousemateColors.Palette[colorIndex], false, colorIndex, Kind: PersonKind.Guest);
        await _housemateRepository.UpsertAsync(guest);

        return guest;
    }
}
