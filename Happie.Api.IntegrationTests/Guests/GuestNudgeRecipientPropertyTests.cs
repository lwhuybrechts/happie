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
using Happie.Api.Services;
using Happie.Shared.Domain;
using Happie.Shared.Resources;
using Microsoft.Extensions.Logging.Abstractions;

namespace Happie.Api.IntegrationTests.Guests;

/// <summary>Property-based tests for the nudge recipient set over housemates and guests.</summary>
public class GuestNudgeRecipientPropertyTests
{
    private static readonly DateOnly Date = new(2030, 5, 17);

    private readonly IHousemateRepository _housemateRepository;
    private readonly IAttendanceRepository _attendanceRepository;
    private readonly IPushSubscriptionRepository _pushSubscriptionRepository;
    private readonly RecordingPushNotificationService _pushNotificationService = new();
    private readonly DayHandler _dayHandler;
    private readonly PushHandler _sut;

    /// <summary>Initializes a new instance of <see cref="GuestNudgeRecipientPropertyTests"/> and truncates all relevant tables.</summary>
    public GuestNudgeRecipientPropertyTests()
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
        TableHelper.TruncateTable(tableServiceClient, "PushSubscriptions");
        TableHelper.TruncateTable(tableServiceClient, "NotificationPreferences");

        var storageClient = new TableStorageClient(tableServiceClient);
        _housemateRepository = new HousemateRepository(storageClient, new HousemateMapper());
        _attendanceRepository = new AttendanceRepository(storageClient, new AttendanceRecordMapper());
        _pushSubscriptionRepository = new PushSubscriptionRepository(storageClient, new PushSubscriptionMapper());

        _dayHandler = new DayHandler(
            _housemateRepository,
            _attendanceRepository,
            new DishRepository(storageClient, new DishRecordMapper()),
            new CommentRepository(storageClient, new CommentMapper()),
            new DayHistoryRepository(storageClient, new DayHistoryEntryMapper()),
            new NoOpPushHandler(),
            new SavedDishRepository(storageClient, new SavedDishMapper()),
            new DayPlanDishLinkRepository(storageClient, new DayPlanDishLinkMapper()));

        _sut = new PushHandler(
            _pushSubscriptionRepository,
            _housemateRepository,
            new NotificationPreferencesRepository(storageClient, new NotificationPreferencesMapper()),
            _pushNotificationService,
            new PushDispatcher(_pushNotificationService, _pushSubscriptionRepository, NullLogger<PushDispatcher>.Instance),
            new SharedStringResolver(),
            NullLogger<PushHandler>.Instance);
    }

    // Feature: happie, Property 10 (guest-attendance): Nudge recipient set
    /// <summary>
    /// For any mix of active and deleted housemates and guests with any attendance, the persons attending the day
    /// according to the day plan, minus the sender, are exactly the active attending persons minus the sender,
    /// regardless of kind. A nudge to that set reaches exactly those persons.
    /// Validates: Requirements 5.4, 5.5, 5.6
    /// </summary>
    [Property(MaxTest = 100)]
    public Property NudgeAsync_AttendingPersonsMinusSender_ReachesExactlyTheEligibleRecipients()
    {
        var personGen = Gen.Elements(PersonKind.Housemate, PersonKind.Guest).SelectMany(kind =>
            Gen.Elements(true, false).SelectMany(isDeleted =>
                Gen.Elements(true, false).Select(isAttending => (Kind: kind, IsDeleted: isDeleted, IsAttending: isAttending))));
        var scenarioGen = Gen.Choose(1, 8).SelectMany(count =>
            personGen.ArrayOf(count).SelectMany(persons =>
                Gen.Choose(0, count - 1).Select(senderIndex => (Persons: persons, SenderIndex: senderIndex))));

        return Prop.ForAll(
            Arb.From(scenarioGen),
            async scenario =>
            {
                // Arrange.
                var householdId = Guid.NewGuid();
                _pushNotificationService.Deliveries.Clear();
                var seededPersons = new List<Housemate>();
                var expectedRecipientIds = new List<Guid>();

                // The sender is always an active person.
                for (var index = 0; index < scenario.Persons.Length; index++)
                {
                    var seed = scenario.Persons[index];
                    var isDeleted = seed.IsDeleted && index != scenario.SenderIndex;
                    var person = new Housemate(Guid.NewGuid(), householdId, "Person " + index, HousemateColors.Palette[index], isDeleted, index, Kind: seed.Kind);
                    await _housemateRepository.UpsertAsync(person);
                    await _pushSubscriptionRepository.UpsertAsync(new PushSubscription(person.Id, householdId, "https://push.example/" + person.Id, "p256dh", "auth", Locale.En));

                    if (seed.IsAttending)
                        await _attendanceRepository.UpsertAsync(new AttendanceRecord(householdId, person.Id, Date, AttendanceStatus.EatingIn, false, null));

                    seededPersons.Add(person);
                    if (!isDeleted && seed.IsAttending && index != scenario.SenderIndex)
                        expectedRecipientIds.Add(person.Id);
                }

                var sender = seededPersons[scenario.SenderIndex];

                // Act.
                var dayPlan = await _dayHandler.GetDayPlanAsync(householdId, Date);
                var recipientIds = dayPlan.Attendance
                    .Where(x => x.Status == AttendanceStatus.EatingIn)
                    .Concat(dayPlan.GuestAttendance!.Where(x => x.Status == AttendanceStatus.EatingIn))
                    .Select(x => x.HousemateId)
                    .Where(x => x != sender.Id)
                    .ToList();
                await _sut.NudgeAsync(householdId, sender.Id, Date, recipientIds, null, "Hello");

                // Assert.
                var deliveredIds = _pushNotificationService.Deliveries
                    .Select(x => x.Subscription.HousemateId)
                    .ToList();

                return (recipientIds.Order().SequenceEqual(expectedRecipientIds.Order())
                        && deliveredIds.Order().SequenceEqual(expectedRecipientIds.Order()))
                    .Label($"Expected {expectedRecipientIds.Count} recipients, day plan gave {recipientIds.Count}, delivered to {deliveredIds.Count}");
            });
    }
}
