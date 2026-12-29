using System.Text.Json;
using Azure.Data.Tables;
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

/// <summary>Integration tests for nudges between housemates and guests.</summary>
public class GuestNudgeIntegrationTests
{
    private static readonly DateOnly Date = new(2030, 5, 17);
    private readonly Guid _householdId = Guid.NewGuid();
    private readonly IHousemateRepository _housemateRepository;
    private readonly IAttendanceRepository _attendanceRepository;
    private readonly IPushSubscriptionRepository _pushSubscriptionRepository;
    private readonly RecordingPushNotificationService _pushNotificationService = new();
    private readonly PushHandler _sut;

    /// <summary>Initializes a new instance of <see cref="GuestNudgeIntegrationTests"/> and truncates all relevant tables.</summary>
    public GuestNudgeIntegrationTests()
    {
        var connectionString = Environment.GetEnvironmentVariable("AZURE_STORAGE_CONNECTION_STRING")
            ?? "UseDevelopmentStorage=true";

        var tableServiceClient = new TableServiceClient(connectionString);

        // Truncate tables BEFORE test execution.
        TableHelper.TruncateTable(tableServiceClient, "Housemates");
        TableHelper.TruncateTable(tableServiceClient, "AttendanceRecords");
        TableHelper.TruncateTable(tableServiceClient, "PushSubscriptions");
        TableHelper.TruncateTable(tableServiceClient, "NotificationPreferences");

        var storageClient = new TableStorageClient(tableServiceClient);
        _housemateRepository = new HousemateRepository(storageClient, new HousemateMapper());
        _attendanceRepository = new AttendanceRepository(storageClient, new AttendanceRecordMapper());
        _pushSubscriptionRepository = new PushSubscriptionRepository(storageClient, new PushSubscriptionMapper());

        _sut = new PushHandler(
            _pushSubscriptionRepository,
            _housemateRepository,
            new NotificationPreferencesRepository(storageClient, new NotificationPreferencesMapper()),
            _pushNotificationService,
            new PushDispatcher(_pushNotificationService, _pushSubscriptionRepository, NullLogger<PushDispatcher>.Instance),
            new SharedStringResolver(),
            NullLogger<PushHandler>.Instance);
    }

    /// <summary>A nudge from a guest reaches the housemate and carries the guest's name as title.</summary>
    [Fact]
    public async Task NudgeAsync_GuestSendsToHousemate_DeliversPayloadWithGuestName()
    {
        // Arrange.
        var guest = await CreatePersonAsync("Guest Gina", PersonKind.Guest, 0);
        var housemate = await CreatePersonAsync("Housemate Hank", PersonKind.Housemate, 1);
        await SubscribeAsync(housemate);

        // Act.
        var result = await _sut.NudgeAsync(_householdId, guest.Id, Date, [housemate.Id], null, "Hello");

        // Assert.
        var delivery = Assert.Single(_pushNotificationService.Deliveries);
        Assert.Equal(
            (housemate.Id, "Guest Gina", true),
            (delivery.Subscription.HousemateId, GetTitle(delivery.Payload), result is not null));
    }

    /// <summary>A nudge from a housemate reaches the guest and carries the housemate's name as title.</summary>
    [Fact]
    public async Task NudgeAsync_HousemateSendsToGuest_DeliversPayloadWithHousemateName()
    {
        // Arrange.
        var housemate = await CreatePersonAsync("Housemate Hank", PersonKind.Housemate, 0);
        var guest = await CreatePersonAsync("Guest Gina", PersonKind.Guest, 1);
        await SubscribeAsync(guest);

        // Act.
        var result = await _sut.NudgeAsync(_householdId, housemate.Id, Date, [guest.Id], null, "Hello");

        // Assert.
        var delivery = Assert.Single(_pushNotificationService.Deliveries);
        Assert.Equal(
            (guest.Id, "Housemate Hank", true),
            (delivery.Subscription.HousemateId, GetTitle(delivery.Payload), result is not null));
    }

    /// <summary>Nudging the attending persons minus the sender reaches exactly those persons.</summary>
    [Fact]
    public async Task NudgeAsync_AttendingPersonsMinusSender_DeliversToExactlyThoseRecipients()
    {
        // Arrange.
        var attendingHousemate = await CreatePersonAsync("Attending Housemate", PersonKind.Housemate, 0);
        var absentHousemate = await CreatePersonAsync("Absent Housemate", PersonKind.Housemate, 1);
        var sendingGuest = await CreatePersonAsync("Sending Guest", PersonKind.Guest, 2);
        var attendingGuest = await CreatePersonAsync("Attending Guest", PersonKind.Guest, 3);
        foreach (var person in new[] { attendingHousemate, absentHousemate, sendingGuest, attendingGuest })
            await SubscribeAsync(person);

        await SetEatingInAsync(attendingHousemate);
        await SetEatingInAsync(sendingGuest);
        await SetEatingInAsync(attendingGuest);

        var recipientIds = (await _attendanceRepository.GetByDateAsync(_householdId, Date))
            .Where(x => x.Status == AttendanceStatus.EatingIn && x.HousemateId != sendingGuest.Id)
            .Select(x => x.HousemateId)
            .ToList();

        // Act.
        await _sut.NudgeAsync(_householdId, sendingGuest.Id, Date, recipientIds, null, "Hello");

        // Assert.
        var deliveredIds = _pushNotificationService.Deliveries
            .Select(x => x.Subscription.HousemateId)
            .Order()
            .ToList();
        Assert.Equal(new[] { attendingHousemate.Id, attendingGuest.Id }.Order(), deliveredIds);
    }

    private async Task<Housemate> CreatePersonAsync(string name, PersonKind kind, int colorIndex)
    {
        var person = new Housemate(Guid.NewGuid(), _householdId, name, HousemateColors.Palette[colorIndex], false, colorIndex, Kind: kind);
        await _housemateRepository.UpsertAsync(person);
        return person;
    }

    private async Task SubscribeAsync(Housemate person)
    {
        var subscription = new PushSubscription(person.Id, _householdId, "https://push.example/" + person.Id, "p256dh", "auth", Locale.En);
        await _pushSubscriptionRepository.UpsertAsync(subscription);
    }

    private async Task SetEatingInAsync(Housemate person)
    {
        await _attendanceRepository.UpsertAsync(new AttendanceRecord(_householdId, person.Id, Date, AttendanceStatus.EatingIn, false, null));
    }

    private static string GetTitle(string payload) =>
        JsonDocument.Parse(payload).RootElement.GetProperty("title").GetString()!;
}
