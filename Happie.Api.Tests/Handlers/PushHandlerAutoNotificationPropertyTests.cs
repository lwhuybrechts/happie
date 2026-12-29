using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;
using Happie.Api.Domain;
using Happie.Api.Handlers;
using Happie.Api.Infrastructure.Repositories;
using Happie.Api.Services;
using Happie.Shared.Domain;
using Happie.Shared.Resources;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace Happie.Api.Tests.Handlers;

/// <summary>Property-based tests for the recipient selection of <see cref="PushHandler.SendAutoNotificationsAsync"/>.</summary>
public class PushHandlerAutoNotificationPropertyTests
{
    private static readonly string[] TranslationKeyOptions =
    [
        TranslationKeys.HistoryAttendanceSet,
        TranslationKeys.HistoryAttendanceSetSelf,
        TranslationKeys.HistoryDishSet,
        TranslationKeys.HistoryDishDeleted,
        TranslationKeys.HistoryDishSetDinnerTimeCleared,
        TranslationKeys.HistoryDinnerTimeSet,
        TranslationKeys.HistoryDinnerTimeCleared,
        TranslationKeys.HistoryDishAndDinnerTimeSet,
        TranslationKeys.HistoryCommentSet,
        TranslationKeys.HistoryCommentDeleted,
        TranslationKeys.HistoryChefStatusChanged,
        TranslationKeys.HistoryGuestAdded,
        TranslationKeys.HistoryGuestRemovedSelf,
    ];

    private readonly Mock<IPushSubscriptionRepository> _pushSubscriptionRepositoryMock = new();
    private readonly Mock<IHousemateRepository> _housemateRepositoryMock = new();
    private readonly Mock<INotificationPreferencesRepository> _notificationPreferencesRepositoryMock = new();
    private readonly Mock<IPushNotificationService> _pushNotificationServiceMock = new();
    private readonly PushHandler _sut;

    /// <summary>Initializes a new instance of <see cref="PushHandlerAutoNotificationPropertyTests"/> with the real dispatcher on a mocked push service.</summary>
    public PushHandlerAutoNotificationPropertyTests()
    {
        _sut = new PushHandler(
            _pushSubscriptionRepositoryMock.Object,
            _housemateRepositoryMock.Object,
            _notificationPreferencesRepositoryMock.Object,
            _pushNotificationServiceMock.Object,
            new PushDispatcher(
                _pushNotificationServiceMock.Object,
                _pushSubscriptionRepositoryMock.Object,
                NullLogger<PushDispatcher>.Instance),
            new SharedStringResolver(),
            NullLogger<PushHandler>.Instance);
    }

    // Feature: push-notification-settings, Property 7: Automatic notification recipients
    /// <summary>
    /// For any household with subscriptions, preferences, actor, resolved type list, date, and today, the notified people are exactly
    /// those who are not the actor, have at least one subscription, and have at least one resolved type enabled whose date scope
    /// contains the date. Each notified person receives one message per device.
    /// Validates: Requirements 3.6, 7.3, 7.4, 7.5, 7.6
    /// </summary>
    [Property(MaxTest = 200)]
    public Property SendAutoNotificationsAsync_GeneratedHousehold_NotifiesExactlyTheEligibleDevices()
    {
        return Prop.ForAll(
            HouseholdArb(),
            async scenario =>
            {
                // Arrange.
                var householdId = Guid.NewGuid();
                var today = DateOnly.FromDateTime(DateTime.UtcNow);
                var date = today.AddDays(scenario.DayOffset);
                var translationKey = TranslationKeyOptions[scenario.KeyIndex];
                var types = NotificationTypeResolver.Resolve(translationKey);

                var personIds = scenario.People.Select(_ => Guid.NewGuid()).ToList();

                // An actor index of -1 is an actor that is not part of the generated people.
                var actorId = scenario.ActorIndex < 0 ? Guid.NewGuid() : personIds[scenario.ActorIndex];
                var subscriptions = CreateSubscriptions(householdId, personIds, scenario.People);
                var preferences = CreatePreferences(householdId, personIds, scenario.People);
                var sentEndpoints = new List<string>();

                SetupGetAllSubscriptions(householdId, subscriptions);
                SetupGetAllPreferences(householdId, preferences);
                SetupGetAllHousemates(householdId);
                SetupPushSendTrack(sentEndpoints);

                // Act.
                await _sut.SendAutoNotificationsAsync(householdId, actorId, date, translationKey, "{}");

                // Assert.
                var expectedEndpoints = Enumerable.Range(0, personIds.Count)
                    .Where(x => personIds[x] != actorId && IsExpectedRecipient(scenario.People[x], types, scenario.DayOffset))
                    .SelectMany(x => subscriptions.Where(y => y.HousemateId == personIds[x]).Select(y => y.Endpoint))
                    .OrderBy(x => x, StringComparer.Ordinal)
                    .ToList();
                var actualEndpoints = sentEndpoints.OrderBy(x => x, StringComparer.Ordinal).ToList();

                return expectedEndpoints.SequenceEqual(actualEndpoints)
                    .Label($"Expected [{string.Join(", ", expectedEndpoints)}] but was [{string.Join(", ", actualEndpoints)}] for key {translationKey} and day offset {scenario.DayOffset}.");
            });
    }

    private void SetupGetAllSubscriptions(Guid householdId, List<Domain.PushSubscription> returns)
    {
        _pushSubscriptionRepositoryMock
            .Setup(x => x.GetAllAsync(householdId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(returns);
    }

    private void SetupGetAllPreferences(Guid householdId, List<NotificationPreferences> returns)
    {
        _notificationPreferencesRepositoryMock
            .Setup(x => x.GetAllAsync(householdId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(returns);
    }

    private void SetupGetAllHousemates(Guid householdId)
    {
        _housemateRepositoryMock
            .Setup(x => x.GetAllAsync(householdId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Housemate>());
    }

    private void SetupPushSendTrack(List<string> sentEndpoints)
    {
        _pushNotificationServiceMock
            .Setup(x => x.SendAsync(It.IsAny<Domain.PushSubscription>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Callback<Domain.PushSubscription, string, CancellationToken>((subscription, _, _) => sentEndpoints.Add(subscription.Endpoint))
            .Returns(Task.CompletedTask);
    }

    // Reference model: a type is enabled unless its bit is set in the disabled mask, and uses the future scope when its bit is set in the future mask.
    private static bool IsExpectedRecipient(
        (int DeviceCount, bool HasRecord, int DisabledMask, int FutureMask) person,
        IReadOnlyList<NotificationType> types,
        int dayOffset)
    {
        if (person.DeviceCount == 0)
            return false;

        return types.Any(type =>
        {
            var bit = 1 << (int)type;
            var isEnabled = !person.HasRecord || (person.DisabledMask & bit) == 0;
            var usesFutureScope = person.HasRecord && (person.FutureMask & bit) != 0;
            var isInScope = usesFutureScope ? dayOffset >= 0 : dayOffset is >= 0 and <= 1;
            return isEnabled && isInScope;
        });
    }

    private static Arbitrary<(int DayOffset, int KeyIndex, int ActorIndex, (int DeviceCount, bool HasRecord, int DisabledMask, int FutureMask)[] People)> HouseholdArb()
    {
        var personGen = Gen.Choose(0, 3).SelectMany(deviceCount =>
            Gen.Elements(true, false).SelectMany(hasRecord =>
                Gen.Choose(0, 255).SelectMany(disabledMask =>
                    Gen.Choose(0, 255).Select(futureMask => (deviceCount, hasRecord, disabledMask, futureMask)))));

        var gen = Gen.Choose(0, 5).SelectMany(personCount =>
            personGen.ArrayOf(personCount).SelectMany(people =>
                Gen.Choose(-1, personCount - 1).SelectMany(actorIndex =>
                    Gen.Choose(0, TranslationKeyOptions.Length - 1).SelectMany(keyIndex =>
                        Gen.Choose(-2, 6).Select(dayOffset => (dayOffset, keyIndex, actorIndex, people))))));

        return Arb.From(gen);
    }

    private static List<Domain.PushSubscription> CreateSubscriptions(
        Guid householdId,
        List<Guid> personIds,
        (int DeviceCount, bool HasRecord, int DisabledMask, int FutureMask)[] people) =>
        Enumerable.Range(0, personIds.Count)
            .SelectMany(x => Enumerable.Range(0, people[x].DeviceCount)
                .Select(device => new Domain.PushSubscription(
                    personIds[x],
                    householdId,
                    $"https://push.example.com/{personIds[x]}/{device}",
                    "p256dhKey",
                    "authKey",
                    device % 2 == 0 ? Locale.Nl : Locale.En)))
            .ToList();

    private static List<NotificationPreferences> CreatePreferences(
        Guid householdId,
        List<Guid> personIds,
        (int DeviceCount, bool HasRecord, int DisabledMask, int FutureMask)[] people) =>
        Enumerable.Range(0, personIds.Count)
            .Where(x => people[x].HasRecord)
            .Select(x => new NotificationPreferences(
                householdId,
                personIds[x],
                CreateTypeSet(people[x].DisabledMask),
                CreateTypeSet(people[x].FutureMask)))
            .ToList();

    private static HashSet<NotificationType> CreateTypeSet(int mask) =>
        Enum.GetValues<NotificationType>()
            .Where(x => (mask & (1 << (int)x)) != 0)
            .ToHashSet();
}
