using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;
using Happie.Api.Domain;
using Happie.Api.Handlers;
using Happie.Api.Infrastructure.Repositories;
using Happie.Api.Results;
using Happie.Api.Services;
using Happie.Shared.Contracts;
using Happie.Shared.Domain;
using Happie.Shared.Resources;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace Happie.Api.Tests.Handlers;

/// <summary>Property-based tests for <see cref="PushHandler.NudgeAsync"/>.</summary>
public class PushHandlerNudgePropertyTests
{
    private readonly Mock<IPushSubscriptionRepository> _pushSubscriptionRepositoryMock = new();
    private readonly Mock<IHousemateRepository> _housemateRepositoryMock = new();
    private readonly Mock<INotificationPreferencesRepository> _notificationPreferencesRepositoryMock = new();
    private readonly Mock<IPushNotificationService> _pushNotificationServiceMock = new();
    private readonly PushHandler _sut;

    /// <summary>Initializes a new instance of <see cref="PushHandlerNudgePropertyTests"/> with mocked dependencies.</summary>
    public PushHandlerNudgePropertyTests()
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

    // Feature: push-notification-settings, Property 8: Nudge outcome partition
    /// <summary>
    /// For any set of recipients with generated subscriptions, preferences and nudge kind, every recipient lands in exactly
    /// one of sent, failed or skipped. No subscription is skipped with PUSH_NOT_ENABLED (also when the type is disabled),
    /// a subscription with the type disabled is skipped with TYPE_DISABLED, and a predefined message uses NudgeStandard
    /// while a custom message uses NudgeCustom.
    /// Validates: Requirements 8.1, 8.2, 8.3, 8.4, 8.5
    /// </summary>
    [Property(MaxTest = 100)]
    public Property NudgeAsync_AnyRecipientsAndPreferences_PartitionsRecipientsIntoSentFailedSkipped()
    {
        return Prop.ForAll(
            RecipientCodesArb(),
            Arb.From(Gen.Elements(true, false)),
            async (recipientCodes, isCustom) =>
            {
                // Arrange.
                var householdId = Guid.NewGuid();
                var senderId = Guid.NewGuid();
                var date = DateOnly.FromDateTime(DateTime.UtcNow);
                var notificationType = isCustom ? NotificationType.NudgeCustom : NotificationType.NudgeStandard;
                var otherType = isCustom ? NotificationType.NudgeStandard : NotificationType.NudgeCustom;
                var recipients = recipientCodes.Select(x => (Id: Guid.NewGuid(), Code: x)).ToList();
                var subscriptions = recipients
                    .Where(x => HasSubscription(x.Code))
                    .Select(x => CreateSubscription(householdId, x.Id))
                    .ToList();
                var preferences = recipients
                    .Select(x => CreatePreferences(householdId, x.Id, IsTypeDisabled(x.Code) ? notificationType : otherType))
                    .ToList();
                var failingIds = recipients.Where(x => DeliveryFails(x.Code)).Select(x => x.Id).ToHashSet();

                SetupGetHousemate(householdId, senderId, new Housemate(senderId, householdId, "Alice", HousemateColors.Palette[0], false));
                SetupGetAllSubscriptions(householdId, subscriptions);
                SetupGetAllPreferences(householdId, preferences);
                SetupPushSend(failingIds);

                // Act.
                var result = await _sut.NudgeAsync(
                    householdId,
                    senderId,
                    date,
                    recipients.Select(x => x.Id).ToList(),
                    isCustom ? null : NudgeMessageKey.PleaseAddAttendance,
                    isCustom ? "Hello" : null);

                // Assert.
                if (result is null)
                    return false.Label("NudgeAsync returned null unexpectedly.");

                var mismatches = recipients
                    .Select(x => (x.Id, Expected: ExpectedOutcome(x.Code), Actual: ActualOutcome(result, x.Id)))
                    .Where(x => x.Expected != x.Actual)
                    .Select(x => $"{x.Id}: expected {x.Expected} but was {x.Actual}")
                    .ToList();

                return (mismatches.Count == 0)
                    .Label($"Outcome mismatches: {string.Join("; ", mismatches)}");
            });
    }

    private void SetupGetHousemate(Guid householdId, Guid housemateId, Housemate returns)
    {
        _housemateRepositoryMock
            .Setup(x => x.GetAsync(householdId, housemateId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(returns);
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

    private void SetupPushSend(HashSet<Guid> failingIds)
    {
        _pushNotificationServiceMock
            .Setup(x => x.SendAsync(It.IsAny<Domain.PushSubscription>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Returns<Domain.PushSubscription, string, CancellationToken>((subscription, _, _) =>
                failingIds.Contains(subscription.HousemateId)
                    ? Task.FromException(new Exception("Push service unavailable."))
                    : Task.CompletedTask);
    }

    // Bit 0: has a subscription. Bit 1: the nudge type is disabled. Bit 2: delivery fails.
    private static Arbitrary<List<int>> RecipientCodesArb() =>
        Arb.From(Gen.Choose(0, 7).ListOf().Select(x => x.Take(6).ToList()));

    private static bool HasSubscription(int code) => (code & 1) != 0;

    private static bool IsTypeDisabled(int code) => (code & 2) != 0;

    private static bool DeliveryFails(int code) => (code & 4) != 0;

    private static string ExpectedOutcome(int code)
    {
        if (!HasSubscription(code))
            return NudgeSkipReasons.PushNotEnabled;

        if (IsTypeDisabled(code))
            return NudgeSkipReasons.TypeDisabled;

        return DeliveryFails(code) ? "FAILED" : "SENT";
    }

    private static string ActualOutcome(NudgeResult result, Guid recipientId)
    {
        var outcomes = result.Skipped
            .Where(x => x.RecipientHousemateId == recipientId)
            .Select(x => x.Reason)
            .Concat(result.Failures.Where(x => x.RecipientHousemateId == recipientId).Select(_ => "FAILED"))
            .ToList();

        return outcomes.Count switch
        {
            0 => "SENT",
            1 => outcomes[0],
            _ => "MULTIPLE",
        };
    }

    private static NotificationPreferences CreatePreferences(Guid householdId, Guid personId, NotificationType disabledType) =>
        new(householdId, personId, new HashSet<NotificationType> { disabledType }, new HashSet<NotificationType>());

    private static Domain.PushSubscription CreateSubscription(Guid householdId, Guid housemateId) =>
        new(housemateId, householdId, "https://push.example.com/endpoint", "p256dhKey", "authKey", Locale.Nl);
}
