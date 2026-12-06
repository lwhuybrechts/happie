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

/// <summary>Property-based tests for guests in the dish and housemate statistics.</summary>
public class GuestStatisticsPropertyTests
{
    private static readonly DateOnly FirstDate = new(2025, 1, 1);

    private readonly IHousemateRepository _housemateRepository;
    private readonly IAttendanceRepository _attendanceRepository;
    private readonly ISavedDishRepository _savedDishRepository;
    private readonly IDayPlanDishLinkRepository _dayPlanDishLinkRepository;
    private readonly DishStatisticsHandler _dishStatisticsHandler;
    private readonly HousemateStatisticsHandler _sut;

    /// <summary>Initializes a new instance of <see cref="GuestStatisticsPropertyTests"/> and truncates all relevant tables.</summary>
    public GuestStatisticsPropertyTests()
    {
        var connectionString = Environment.GetEnvironmentVariable("AZURE_STORAGE_CONNECTION_STRING")
            ?? "UseDevelopmentStorage=true";

        var tableServiceClient = new TableServiceClient(connectionString);

        TableHelper.TruncateTable(tableServiceClient, "Housemates");
        TableHelper.TruncateTable(tableServiceClient, "AttendanceRecords");
        TableHelper.TruncateTable(tableServiceClient, "SavedDishes");
        TableHelper.TruncateTable(tableServiceClient, "DayPlanDishLinks");

        var storageClient = new TableStorageClient(tableServiceClient);

        _housemateRepository = new HousemateRepository(storageClient, new HousemateMapper());
        _attendanceRepository = new AttendanceRepository(storageClient, new AttendanceRecordMapper());
        _savedDishRepository = new SavedDishRepository(storageClient, new SavedDishMapper());
        _dayPlanDishLinkRepository = new DayPlanDishLinkRepository(storageClient, new DayPlanDishLinkMapper());

        _dishStatisticsHandler = new DishStatisticsHandler(
            _attendanceRepository,
            _dayPlanDishLinkRepository,
            _savedDishRepository,
            _housemateRepository);

        _sut = new HousemateStatisticsHandler(
            _attendanceRepository,
            _dayPlanDishLinkRepository,
            _savedDishRepository,
            _housemateRepository);
    }

    // Feature: happie, Property 11 (guest-attendance): Stats aggregation parity
    /// <summary>
    /// For any pattern of eating-in days, chef days and dish links, the dish and housemate statistics of a guest
    /// equal the statistics of a housemate with the same attendance records.
    /// Validates: Requirements 6.1, 6.2
    /// </summary>
    [Property(MaxTest = 100)]
    public Property GetStatisticsAsync_GuestAndHousemateWithSameRecords_ProduceIdenticalStatistics()
    {
        // Day states: 0 no record, 1 eating in, 2 chef, 3 chef with dish, 4 eating in with dish.
        return Prop.ForAll(
            Arb.From(Gen.Choose(0, 4).ArrayOf(20)),
            async dayStates =>
            {
                // Arrange.
                var housemateSnapshot = await CreateScenarioAndGetSnapshotAsync(PersonKind.Housemate, dayStates);

                // Act.
                var guestSnapshot = await CreateScenarioAndGetSnapshotAsync(PersonKind.Guest, dayStates);

                // Assert.
                return (housemateSnapshot == guestSnapshot)
                    .Label($"Expected guest statistics to equal housemate statistics but got{Environment.NewLine}housemate: {housemateSnapshot}{Environment.NewLine}guest:     {guestSnapshot}");
            });
    }

    // Feature: happie, Property 12 (guest-attendance): Stats range visibility
    /// <summary>
    /// A guest appears in the cooking shares of a time range if and only if the guest is not deleted and has at least
    /// one attendance record within that range. On a dish timeline a guest additionally needs to have cooked that dish.
    /// Housemates always appear.
    /// Validates: Requirements 6.3, 6.4, 6.5
    /// </summary>
    [Property(MaxTest = 100)]
    public Property GetStatisticsAsync_AnyGuestsAndRange_GuestVisibleOnlyWithAttendanceInRangeAndNotDeleted()
    {
        return Prop.ForAll(
            Arb.From(Gen.Choose(0, 4).SelectMany(guestCount =>
                Gen.Elements(true, false).SelectMany(isDeleted =>
                        Gen.Choose(0, 6).SelectMany(dayCount => Gen.Choose(0, 59).ArrayOf(dayCount))
                            .Select(dayOffsets => (IsDeleted: isDeleted, DayOffsets: dayOffsets)))
                    .ArrayOf(guestCount)
                    .SelectMany(guests => Gen.Choose(0, 59).SelectMany(fromOffset =>
                        Gen.Choose(0, 30).Select(length => (Guests: guests, FromOffset: fromOffset, ToOffset: fromOffset + length)))))),
            async scenario =>
            {
                // Arrange.
                var householdId = Guid.NewGuid();
                var from = FirstDate.AddDays(scenario.FromOffset);
                var to = FirstDate.AddDays(scenario.ToOffset);

                var housemate = new Housemate(Guid.NewGuid(), householdId, "Housemate", HousemateColors.Palette[0], false, 0);
                await _housemateRepository.UpsertAsync(housemate);
                await _savedDishRepository.UpsertAsync(new SavedDish(Guid.NewGuid(), householdId, "Dish", false));

                var expectedGuestIds = new HashSet<Guid>();
                var allGuestIds = new List<Guid>();
                for (var index = 0; index < scenario.Guests.Length; index++)
                {
                    var guestScenario = scenario.Guests[index];
                    var guest = new Housemate(Guid.NewGuid(), householdId, "Guest " + index, HousemateColors.Palette[index + 1], guestScenario.IsDeleted, index + 1, Kind: PersonKind.Guest);
                    await _housemateRepository.UpsertAsync(guest);
                    allGuestIds.Add(guest.Id);

                    foreach (var date in guestScenario.DayOffsets.Select(x => FirstDate.AddDays(x)).Distinct())
                        await _attendanceRepository.UpsertAsync(new AttendanceRecord(householdId, guest.Id, date, AttendanceStatus.EatingIn, true, null));

                    var hasAttendanceInRange = guestScenario.DayOffsets
                        .Select(x => FirstDate.AddDays(x))
                        .Any(x => x >= from && x <= to);
                    if (!guestScenario.IsDeleted && hasAttendanceInRange)
                        expectedGuestIds.Add(guest.Id);
                }

                // Act.
                var housemateStatistics = await _sut.GetStatisticsAsync(householdId, housemate.Id, from, to);
                var savedDishes = await _savedDishRepository.GetAllAsync(householdId);
                var dishTimeline = await _dishStatisticsHandler.GetTimelineAsync(householdId, savedDishes[0].Id, from, to);
                var dishStatistics = await _dishStatisticsHandler.GetStatisticsAsync(householdId, savedDishes[0].Id, from, to);

                // Assert.
                // The dish is never cooked in this scenario, so no guest gets a timeline row.
                var expectedTimelinePersonIds = new List<Guid> { housemate.Id };
                var expectedPersonIds = expectedGuestIds.Append(housemate.Id).OrderBy(x => x).ToList();
                var sharesIds = housemateStatistics.CookingShares.Select(x => x.HousemateId).OrderBy(x => x).ToList();
                var timelineIds = dishTimeline.Entries.Select(x => x.HousemateId).OrderBy(x => x).ToList();
                var dishSharesIds = dishStatistics.CookingShares.Select(x => x.HousemateId).OrderBy(x => x).ToList();

                return (expectedPersonIds.SequenceEqual(sharesIds)
                        && expectedTimelinePersonIds.SequenceEqual(timelineIds)
                        && expectedPersonIds.SequenceEqual(dishSharesIds))
                    .Label($"Expected {expectedPersonIds.Count} visible person(s) of {allGuestIds.Count} guest(s) in range {from} to {to} but got {sharesIds.Count} in housemate shares, {timelineIds.Count} in the dish timeline and {dishSharesIds.Count} in dish shares");
            });
    }

    private async Task<string> CreateScenarioAndGetSnapshotAsync(PersonKind kind, int[] dayStates)
    {
        var householdId = Guid.NewGuid();
        var person = new Housemate(Guid.NewGuid(), householdId, "Person", HousemateColors.Palette[0], false, 0, Kind: kind);
        var savedDish = new SavedDish(Guid.NewGuid(), householdId, "Dish", false);
        await _housemateRepository.UpsertAsync(person);
        await _savedDishRepository.UpsertAsync(savedDish);

        for (var index = 0; index < dayStates.Length; index++)
        {
            var date = FirstDate.AddDays(index);
            var state = dayStates[index];

            if (state > 0)
                await _attendanceRepository.UpsertAsync(new AttendanceRecord(householdId, person.Id, date, AttendanceStatus.EatingIn, state is 2 or 3, null));

            if (state is 3 or 4)
                await _dayPlanDishLinkRepository.CreateAsync(new DayPlanDishLink(householdId, date, savedDish.Id, 0));
        }

        var from = FirstDate;
        var to = FirstDate.AddDays(dayStates.Length - 1);
        var housemateStatistics = await _sut.GetStatisticsAsync(householdId, person.Id, from, to);
        var dishStatistics = await _dishStatisticsHandler.GetStatisticsAsync(householdId, savedDish.Id, from, to);
        var dishTimeline = await _dishStatisticsHandler.GetTimelineAsync(householdId, savedDish.Id, from, to);

        // A person without any record in range is legitimately hidden for guests, so the snapshots only compare persons with records.
        if (dayStates.All(x => x == 0))
            return "no records";

        var housemateShares = string.Join(",", housemateStatistics.CookingShares.Select(x => $"{x.HousemateName}:{x.HousemateColor}:{x.ChefDayCount}"));
        var topDishes = string.Join(",", housemateStatistics.TopDishes.Select(x => $"{x.Description}:{x.Count}"));
        var dishShares = string.Join(",", dishStatistics.CookingShares.Select(x => $"{x.HousemateName}:{x.HousemateColor}:{x.ChefDayCount}"));
        // A guest only gets a timeline row after cooking the dish, so rows without cooking days are left out of the comparison.
        var timelineEntries = string.Join(";", dishTimeline.Entries.Where(x => x.CookingDays.Count > 0).Select(x => $"{x.HousemateName}:{x.HousemateColor}:{x.SortOrder}:{string.Join(",", x.CookingDays)}"));

        return $"{housemateStatistics.TimesCooked}|{housemateStatistics.AllTimeTimesCooked}|{housemateStatistics.DaysEatingIn}|{housemateStatistics.CookRatioDays}|{housemateStatistics.CookRatioEatingInDays}|{housemateStatistics.LongestStreak}|{housemateStatistics.BusiestWeek}|{housemateShares}|{topDishes}"
            + $"||{dishStatistics.TimesCooked}|{dishStatistics.AllTimeTimesCooked}|{dishStatistics.LastCookedDate}|{dishStatistics.FirstCookedDate}|{dishShares}|{timelineEntries}|{dishTimeline.FirstCookedDate}";
    }
}
