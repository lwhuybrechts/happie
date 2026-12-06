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
using Happie.Shared.Domain;

namespace Happie.Api.IntegrationTests.Guests;

/// <summary>Property-based tests for guest attendance in the day plan.</summary>
public class GuestDayPropertyTests
{
    private static readonly DateOnly Date = new(2030, 5, 17);

    private readonly IHousemateRepository _housemateRepository;
    private readonly IAttendanceRepository _attendanceRepository;
    private readonly ICommentRepository _commentRepository;
    private readonly DayHandler _sut;

    /// <summary>Initializes a new instance of <see cref="GuestDayPropertyTests"/> and truncates all relevant tables.</summary>
    public GuestDayPropertyTests()
    {
        var connectionString = Environment.GetEnvironmentVariable("AZURE_STORAGE_CONNECTION_STRING")
            ?? "UseDevelopmentStorage=true";

        var tableServiceClient = new TableServiceClient(connectionString);

        TableHelper.TruncateTable(tableServiceClient, "Housemates");
        TableHelper.TruncateTable(tableServiceClient, "AttendanceRecords");
        TableHelper.TruncateTable(tableServiceClient, "DishRecords");
        TableHelper.TruncateTable(tableServiceClient, "Comments");
        TableHelper.TruncateTable(tableServiceClient, "DayHistory");
        TableHelper.TruncateTable(tableServiceClient, "SavedDishes");
        TableHelper.TruncateTable(tableServiceClient, "DayPlanDishLinks");

        var storageClient = new TableStorageClient(tableServiceClient);

        _housemateRepository = new HousemateRepository(storageClient, new HousemateMapper());
        _attendanceRepository = new AttendanceRepository(storageClient, new AttendanceRecordMapper());
        _commentRepository = new CommentRepository(storageClient, new CommentMapper());

        _sut = new DayHandler(
            _housemateRepository,
            _attendanceRepository,
            new DishRepository(storageClient, new DishRecordMapper()),
            _commentRepository,
            new DayHistoryRepository(storageClient, new DayHistoryEntryMapper()),
            new NoOpPushHandler(),
            new SavedDishRepository(storageClient, new SavedDishMapper()),
            new DayPlanDishLinkRepository(storageClient, new DayPlanDishLinkMapper()));
    }

    // Feature: happie, Property 1 (guest-attendance): Guest attendance transition
    /// <summary>
    /// For any number of housemates already eating in, adding a guest yields exactly one EatingIn record and
    /// raises the eating-in count by one. Removing the guest yields no record and restores the count.
    /// Validates: Requirements 1.3, 1.4, 1.6, 5.1, 5.2
    /// </summary>
    [Property(MaxTest = 100)]
    public Property AddGuestToDayAsync_ThenRemove_CountRisesAndFallsByOne()
    {
        return Prop.ForAll(
            Arb.From(Gen.Choose(0, 5)),
            async eatingInHousemateCount =>
            {
                // Arrange.
                var householdId = Guid.NewGuid();
                for (var index = 0; index < eatingInHousemateCount; index++)
                    await CreateEatingInHousemateAsync(householdId, index);

                var guest = await CreateGuestAsync(householdId, eatingInHousemateCount);
                var countBefore = await GetEatingInCountAsync(householdId);

                // Act.
                await _sut.AddGuestToDayAsync(householdId, Date, guest.Id, guest.Id);
                var countAfterAdd = await GetEatingInCountAsync(householdId);
                var recordsAfterAdd = (await _attendanceRepository.GetByDateAsync(householdId, Date))
                    .Where(x => x.HousemateId == guest.Id)
                    .ToList();

                await _sut.RemoveGuestFromDayAsync(householdId, Date, guest.Id, guest.Id);
                var countAfterRemove = await GetEatingInCountAsync(householdId);
                var recordAfterRemove = await _attendanceRepository.GetAsync(householdId, Date, guest.Id);

                // Assert.
                return (recordsAfterAdd.Count == 1
                        && recordsAfterAdd[0].Status == AttendanceStatus.EatingIn
                        && countAfterAdd == countBefore + 1
                        && recordAfterRemove is null
                        && countAfterRemove == countBefore)
                    .Label($"Expected count {countBefore} -> {countBefore + 1} -> {countBefore} with one EatingIn record after add, but got {countAfterAdd} / {countAfterRemove} with {recordsAfterAdd.Count} record(s) and record after remove {(recordAfterRemove is null ? "absent" : "present")}");
            });
    }

    // Feature: happie, Property 2 (guest-attendance): Comment lifecycle
    /// <summary>
    /// For any sequence of add and remove operations on a guest, a comment exists for that guest on that date
    /// if and only if the guest's attendance record exists. An add operation adds the guest and writes a comment.
    /// Validates: Requirements 1.8, 4.4, 4.5, 4.6
    /// </summary>
    [Property(MaxTest = 100)]
    public Property RemoveGuestFromDayAsync_AnyOperationSequence_CommentExistsOnlyWithAttendanceRecord()
    {
        return Prop.ForAll(
            Arb.From(Gen.Choose(1, 8).SelectMany(x => Gen.Elements(true, false).ArrayOf(x))),
            async operations =>
            {
                // Arrange.
                var householdId = Guid.NewGuid();
                var guest = await CreateGuestAsync(householdId, 0);
                var failure = string.Empty;

                // Act.
                for (var index = 0; index < operations.Length && failure.Length == 0; index++)
                {
                    if (operations[index])
                    {
                        await _sut.AddGuestToDayAsync(householdId, Date, guest.Id, guest.Id);
                        await _sut.UpsertCommentAsync(householdId, Date, guest.Id, "Comment " + index, guest.Id);
                    }
                    else
                    {
                        await _sut.RemoveGuestFromDayAsync(householdId, Date, guest.Id, guest.Id);
                    }

                    var record = await _attendanceRepository.GetAsync(householdId, Date, guest.Id);
                    var comment = await _commentRepository.GetAsync(householdId, Date, guest.Id);
                    if ((record is not null) != (comment is not null))
                        failure = $"After operation {index} ({(operations[index] ? "add" : "remove")}) record is {(record is null ? "absent" : "present")} but comment is {(comment is null ? "absent" : "present")}";
                }

                // Assert.
                return (failure.Length == 0).Label(failure);
            });
    }

    // Feature: happie, Property 9 (guest-attendance): Eating-in count identity
    /// <summary>
    /// For any mix of housemate statuses and attending guests, the number of EatingIn entries in the day plan
    /// (housemates plus guests) equals the number of EatingIn attendance records, and guests never appear in the housemate list.
    /// Validates: Requirements 5.1, 5.2
    /// </summary>
    [Property(MaxTest = 100)]
    public Property GetDayPlanAsync_MixedHousematesAndGuests_EatingInCountEqualsRecordCount()
    {
        return Prop.ForAll(
            Arb.From(Gen.Choose(0, 5).SelectMany(housemateCount =>
                Gen.Elements(AttendanceStatus.Unknown, AttendanceStatus.EatingIn, AttendanceStatus.NotEatingIn)
                    .ArrayOf(housemateCount)
                    .SelectMany(housemateStatuses => Gen.Choose(0, 5).SelectMany(guestCount =>
                        Gen.Elements(true, false)
                            .ArrayOf(guestCount)
                            .Select(guestAttends => (HousemateStatuses: housemateStatuses, GuestAttends: guestAttends)))))),
            async scenario =>
            {
                // Arrange.
                var householdId = Guid.NewGuid();
                for (var index = 0; index < scenario.HousemateStatuses.Length; index++)
                {
                    var housemate = new Housemate(Guid.NewGuid(), householdId, "Housemate " + index, HousemateColors.Palette[index], false, index);
                    await _housemateRepository.UpsertAsync(housemate);
                    await _attendanceRepository.UpsertAsync(new AttendanceRecord(householdId, housemate.Id, Date, scenario.HousemateStatuses[index], false, null));
                }

                var guestIds = new List<Guid>();
                for (var index = 0; index < scenario.GuestAttends.Length; index++)
                {
                    var guest = await CreateGuestAsync(householdId, 10 + index);
                    guestIds.Add(guest.Id);
                    if (scenario.GuestAttends[index])
                        await _sut.AddGuestToDayAsync(householdId, Date, guest.Id, guest.Id);
                }

                // Act.
                var dayPlan = await _sut.GetDayPlanAsync(householdId, Date);
                var recordCount = (await _attendanceRepository.GetByDateAsync(householdId, Date))
                    .Count(x => x.Status == AttendanceStatus.EatingIn);
                var planCount = dayPlan.Attendance.Count(x => x.Status == AttendanceStatus.EatingIn)
                    + dayPlan.GuestAttendance!.Count(x => x.Status == AttendanceStatus.EatingIn);

                // Assert.
                var guestsInHousemateList = dayPlan.Attendance.Count(x => guestIds.Contains(x.HousemateId));

                return (planCount == recordCount
                        && guestsInHousemateList == 0
                        && dayPlan.GuestAttendance!.Count == scenario.GuestAttends.Count(x => x))
                    .Label($"Expected plan count {recordCount} but got {planCount}; guests in housemate list {guestsInHousemateList}");
            });
    }

    private async Task<Housemate> CreateGuestAsync(Guid householdId, int colorIndex)
    {
        var guest = new Housemate(Guid.NewGuid(), householdId, "Guest " + colorIndex, HousemateColors.Palette[colorIndex], false, colorIndex, Kind: PersonKind.Guest);
        await _housemateRepository.UpsertAsync(guest);

        return guest;
    }

    private async Task CreateEatingInHousemateAsync(Guid householdId, int colorIndex)
    {
        var housemate = new Housemate(Guid.NewGuid(), householdId, "Housemate " + colorIndex, HousemateColors.Palette[colorIndex], false, colorIndex);
        await _housemateRepository.UpsertAsync(housemate);
        await _attendanceRepository.UpsertAsync(new AttendanceRecord(householdId, housemate.Id, Date, AttendanceStatus.EatingIn, false, null));
    }

    private async Task<int> GetEatingInCountAsync(Guid householdId)
    {
        var dayPlan = await _sut.GetDayPlanAsync(householdId, Date);

        return dayPlan.Attendance.Count(x => x.Status == AttendanceStatus.EatingIn)
            + dayPlan.GuestAttendance!.Count(x => x.Status == AttendanceStatus.EatingIn);
    }
}
