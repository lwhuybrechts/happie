using System.Net;
using System.Text.Json;
using ExpectedObjects;
using Happie.Api.Handlers;
using Happie.Api.Infrastructure.Repositories;
using Happie.Api.Services;
using Happie.Shared.Contracts;
using Happie.Api.Domain;
using Happie.Shared.Domain;
using Happie.Shared.Resources;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using WebPush;

namespace Happie.Api.Tests.Handlers;

/// <summary>Unit tests for <see cref="PushHandler"/>.</summary>
public class PushHandlerTests
{
    private readonly Mock<IPushSubscriptionRepository> _pushSubscriptionRepositoryMock = new();
    private readonly Mock<IHousemateRepository> _housemateRepositoryMock = new();
    private readonly Mock<INotificationPreferencesRepository> _notificationPreferencesRepositoryMock = new();
    private readonly Mock<IPushNotificationService> _pushNotificationServiceMock = new();
    private readonly SharedStringResolver _sharedStringResolver = new();
    private readonly PushHandler _sut;

    /// <summary>Initializes a new instance of <see cref="PushHandlerTests"/> with mocked dependencies.</summary>
    public PushHandlerTests()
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
            _sharedStringResolver,
            NullLogger<PushHandler>.Instance);
    }

    /// <summary>A custom nudge message of exactly 20 characters is accepted.</summary>
    [Fact]
    public async Task NudgeAsync_MessageExactly20Chars_ReturnsResult()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var senderHousemateId = Guid.NewGuid();
        var recipientId = Guid.NewGuid();
        var date = new DateOnly(2025, 7, 15);
        var message = new string('A', 20);

        SetupGetHousemate(householdId, senderHousemateId, CreateHousemate(householdId, senderHousemateId, "Alice"));
        SetupGetAllSubscriptions(householdId, new List<Domain.PushSubscription>());
        SetupGetAllPreferences(householdId, new List<NotificationPreferences>());

        // Act.
        var result = await _sut.NudgeAsync(householdId, senderHousemateId, date, new[] { recipientId }, null, message);

        // Assert.
        Assert.NotNull(result);
    }

    /// <summary>A custom nudge message of 21 characters is rejected (returns null).</summary>
    [Fact]
    public async Task NudgeAsync_Message21Chars_ReturnsNull()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var senderHousemateId = Guid.NewGuid();
        var recipientId = Guid.NewGuid();
        var date = new DateOnly(2025, 7, 15);
        var message = new string('A', 21);

        // Act.
        var result = await _sut.NudgeAsync(householdId, senderHousemateId, date, new[] { recipientId }, null, message);

        // Assert.
        Assert.Null(result);
    }

    /// <summary>When both predefinedMessageKey and message are set, the nudge is rejected.</summary>
    [Fact]
    public async Task NudgeAsync_BothPredefinedAndMessage_ReturnsNull()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var senderHousemateId = Guid.NewGuid();
        var recipientId = Guid.NewGuid();
        var date = new DateOnly(2025, 7, 15);

        // Act.
        var result = await _sut.NudgeAsync(householdId, senderHousemateId, date, new[] { recipientId }, NudgeMessageKey.PleaseAddAttendance, "Hello");

        // Assert.
        Assert.Null(result);
    }

    /// <summary>When neither predefinedMessageKey nor message is set, the nudge is rejected.</summary>
    [Fact]
    public async Task NudgeAsync_NeitherPredefinedNorMessage_ReturnsNull()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var senderHousemateId = Guid.NewGuid();
        var recipientId = Guid.NewGuid();
        var date = new DateOnly(2025, 7, 15);

        // Act.
        var result = await _sut.NudgeAsync(householdId, senderHousemateId, date, new[] { recipientId }, null, null);

        // Assert.
        Assert.Null(result);
    }

    /// <summary>Auto-notification is not sent to the housemate who made the change.</summary>
    [Fact]
    public async Task SendAutoNotificationsAsync_ActorExcludedFromRecipients_ActorDoesNotReceiveNotification()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        var otherHousemateId = Guid.NewGuid();
        var date = DateOnly.FromDateTime(DateTime.UtcNow);
        SetupActorAndOtherHousemateSubscriptions(householdId, actorId, otherHousemateId);

        // Act.
        await _sut.SendAutoNotificationsAsync(householdId, actorId, date, TranslationKeys.HistoryAttendanceSet, """{"name":"Alice","status":"EatingIn"}""");

        // Assert.
        VerifySentTo(actorId, Times.Never());
    }

    /// <summary>Auto-notification is still sent to the other housemates when the actor is excluded.</summary>
    [Fact]
    public async Task SendAutoNotificationsAsync_ActorExcludedFromRecipients_OtherHousemateReceivesNotification()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        var otherHousemateId = Guid.NewGuid();
        var date = DateOnly.FromDateTime(DateTime.UtcNow);
        SetupActorAndOtherHousemateSubscriptions(householdId, actorId, otherHousemateId);

        // Act.
        await _sut.SendAutoNotificationsAsync(householdId, actorId, date, TranslationKeys.HistoryAttendanceSet, """{"name":"Alice","status":"EatingIn"}""");

        // Assert.
        VerifySentTo(otherHousemateId, Times.Once());
    }

    /// <summary>When push service throws, SendAutoNotificationsAsync does not propagate the exception.</summary>
    [Fact]
    public async Task SendAutoNotificationsAsync_PushServiceThrows_DoesNotThrow()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        var recipientId = Guid.NewGuid();
        var date = DateOnly.FromDateTime(DateTime.UtcNow);

        var recipientSubscription = CreateSubscription(householdId, recipientId);

        SetupGetAllSubscriptions(householdId, new List<Domain.PushSubscription> { recipientSubscription });
        SetupGetAllPreferences(householdId, new List<NotificationPreferences>());
        SetupGetAllHousemates(householdId, new List<Housemate>
        {
            CreateHousemate(householdId, actorId, "Alice"),
            CreateHousemate(householdId, recipientId, "Bob"),
        });

        _pushNotificationServiceMock
            .Setup(x => x.SendAsync(It.IsAny<Domain.PushSubscription>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("Push service unavailable."));

        // Act.
        // Should not throw even though push service fails.
        var exception = await Record.ExceptionAsync(() =>
            _sut.SendAutoNotificationsAsync(householdId, actorId, date, TranslationKeys.HistoryAttendanceSet, """{"name":"Alice","status":"EatingIn"}"""));

        // Assert.
        Assert.Null(exception);
    }

    /// <summary>Auto-notifications resolve the Dutch text for a recipient with the Dutch locale.</summary>
    [Fact]
    public async Task SendAutoNotificationsAsync_TwoRecipients_ResolvesDutchForDutchRecipient()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        var dutchRecipientId = Guid.NewGuid();
        var englishRecipientId = Guid.NewGuid();
        var date = DateOnly.FromDateTime(DateTime.UtcNow);
        var translationKey = TranslationKeys.HistoryAttendanceSet;
        var parameters = """{"name":"Alice","status":"EatingIn"}""";
        SetupTwoRecipientsWithLocales(householdId, actorId, dutchRecipientId, englishRecipientId);
        var capturedPayloads = SetupCapturePayloadsByHousemate();

        // Act.
        await _sut.SendAutoNotificationsAsync(householdId, actorId, date, translationKey, parameters);

        // Assert.
        Assert.Contains("Mee-eten", capturedPayloads[dutchRecipientId]);
    }

    /// <summary>Auto-notifications resolve the English text for a recipient with the English locale.</summary>
    [Fact]
    public async Task SendAutoNotificationsAsync_TwoRecipients_ResolvesEnglishForEnglishRecipient()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        var dutchRecipientId = Guid.NewGuid();
        var englishRecipientId = Guid.NewGuid();
        var date = DateOnly.FromDateTime(DateTime.UtcNow);
        var translationKey = TranslationKeys.HistoryAttendanceSet;
        var parameters = """{"name":"Alice","status":"EatingIn"}""";
        SetupTwoRecipientsWithLocales(householdId, actorId, dutchRecipientId, englishRecipientId);
        var capturedPayloads = SetupCapturePayloadsByHousemate();

        // Act.
        await _sut.SendAutoNotificationsAsync(householdId, actorId, date, translationKey, parameters);

        // Assert.
        Assert.Contains("Eating in", capturedPayloads[englishRecipientId]);
    }

    /// <summary>Auto-notifications resolve GUID-based "name" parameter to current housemate name in payload.</summary>
    [Fact]
    public async Task SendAutoNotificationsAsync_GuidNameParameter_PayloadContainsCurrentName()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        var subjectHousemateId = Guid.NewGuid();
        var recipientId = Guid.NewGuid();
        var date = DateOnly.FromDateTime(DateTime.UtcNow);
        var translationKey = TranslationKeys.HistoryAttendanceSet;
        var parameters = JsonSerializer.Serialize(new Dictionary<string, string>
        {
            ["name"] = subjectHousemateId.ToString(),
            ["status"] = "EatingIn"
        });

        SetupGuidNameScenario(householdId, actorId, subjectHousemateId, recipientId);
        var capturedPayloads = SetupCapturePayloadsByHousemate();

        // Act.
        await _sut.SendAutoNotificationsAsync(householdId, actorId, date, translationKey, parameters);

        // Assert.
        Assert.Contains("Bob", capturedPayloads[recipientId]);
    }

    /// <summary>Auto-notifications do not leave the GUID of the "name" parameter in the payload.</summary>
    [Fact]
    public async Task SendAutoNotificationsAsync_GuidNameParameter_PayloadDoesNotContainGuid()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        var subjectHousemateId = Guid.NewGuid();
        var recipientId = Guid.NewGuid();
        var date = DateOnly.FromDateTime(DateTime.UtcNow);
        var translationKey = TranslationKeys.HistoryAttendanceSet;
        var parameters = JsonSerializer.Serialize(new Dictionary<string, string>
        {
            ["name"] = subjectHousemateId.ToString(),
            ["status"] = "EatingIn"
        });
        SetupGuidNameScenario(householdId, actorId, subjectHousemateId, recipientId);
        var capturedPayloads = SetupCapturePayloadsByHousemate();

        // Act.
        await _sut.SendAutoNotificationsAsync(householdId, actorId, date, translationKey, parameters);

        // Assert.
        Assert.DoesNotContain(subjectHousemateId.ToString(), capturedPayloads[recipientId]);
    }

    /// <summary>Auto-notification excludes the actor from recipients.</summary>
    [Fact]
    public async Task SendAutoNotificationsAsync_ExcludesActor_DoesNotSendToActor()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        var recipientId = Guid.NewGuid();
        var date = DateOnly.FromDateTime(DateTime.UtcNow);
        var translationKey = TranslationKeys.HistoryDishSet;
        var parameters = """{"description":"Pizza"}""";
        SetupActorAndOtherHousemateSubscriptions(householdId, actorId, recipientId);

        // Act.
        await _sut.SendAutoNotificationsAsync(householdId, actorId, date, translationKey, parameters);

        // Assert.
        VerifySentTo(actorId, Times.Never());
    }

    /// <summary>Auto-notification is sent to the other recipient while the actor is excluded.</summary>
    [Fact]
    public async Task SendAutoNotificationsAsync_ExcludesActor_SendsToOtherRecipient()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        var recipientId = Guid.NewGuid();
        var date = DateOnly.FromDateTime(DateTime.UtcNow);
        var translationKey = TranslationKeys.HistoryDishSet;
        var parameters = """{"description":"Pizza"}""";
        SetupActorAndOtherHousemateSubscriptions(householdId, actorId, recipientId);

        // Act.
        await _sut.SendAutoNotificationsAsync(householdId, actorId, date, translationKey, parameters);

        // Assert.
        VerifySentTo(recipientId, Times.Once());
    }

    /// <summary>Predefined nudge message resolves to Dutch for a recipient with the Dutch locale.</summary>
    [Fact]
    public async Task NudgeAsync_PredefinedKey_ResolvesDutchForDutchRecipient()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var senderHousemateId = Guid.NewGuid();
        var dutchRecipientId = Guid.NewGuid();
        var englishRecipientId = Guid.NewGuid();
        var date = new DateOnly(2025, 3, 15);
        SetupNudgeToDutchAndEnglishRecipients(householdId, senderHousemateId, dutchRecipientId, englishRecipientId);
        var capturedPayloads = SetupCapturePayloadsByHousemate();

        // Act.
        await _sut.NudgeAsync(householdId, senderHousemateId, date, new[] { dutchRecipientId, englishRecipientId }, NudgeMessageKey.PleaseAddAttendance, null);

        // Assert.
        Assert.Contains("Vul je aanwezigheid in voor 15 maart", capturedPayloads[dutchRecipientId]);
    }

    /// <summary>Predefined nudge message resolves to English for a recipient with the English locale.</summary>
    [Fact]
    public async Task NudgeAsync_PredefinedKey_ResolvesEnglishForEnglishRecipient()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var senderHousemateId = Guid.NewGuid();
        var dutchRecipientId = Guid.NewGuid();
        var englishRecipientId = Guid.NewGuid();
        var date = new DateOnly(2025, 3, 15);
        SetupNudgeToDutchAndEnglishRecipients(householdId, senderHousemateId, dutchRecipientId, englishRecipientId);
        var capturedPayloads = SetupCapturePayloadsByHousemate();

        // Act.
        await _sut.NudgeAsync(householdId, senderHousemateId, date, new[] { dutchRecipientId, englishRecipientId }, NudgeMessageKey.PleaseAddAttendance, null);

        // Assert.
        Assert.Contains("Please add your attendance for March 15", capturedPayloads[englishRecipientId]);
    }

    /// <summary>Custom nudge message is sent as-is without resolution via SharedStringResolver.</summary>
    [Fact]
    public async Task NudgeAsync_CustomMessage_DoesNotResolveViaSharedResolver()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var senderHousemateId = Guid.NewGuid();
        var recipientId = Guid.NewGuid();
        var date = new DateOnly(2025, 7, 15);
        var customMessage = "Kom je eten?";

        SetupGetHousemate(householdId, senderHousemateId, CreateHousemate(householdId, senderHousemateId, "Alice"));
        SetupGetAllSubscriptions(householdId, new List<Domain.PushSubscription> { CreateSubscription(householdId, recipientId, Locale.En) });
        SetupGetAllPreferences(householdId, new List<NotificationPreferences>());

        var capturedPayload = string.Empty;
        _pushNotificationServiceMock
            .Setup(x => x.SendAsync(It.IsAny<Domain.PushSubscription>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Callback<Domain.PushSubscription, string, CancellationToken>((_, payload, _) =>
                capturedPayload = payload)
            .Returns(Task.CompletedTask);

        // Act.
        await _sut.NudgeAsync(householdId, senderHousemateId, date, new[] { recipientId }, null, customMessage);

        // Assert.
        Assert.Contains("Kom je eten?", capturedPayload);
    }

    /// <summary>When push service throws during nudge, the failure is recorded but delivery continues to other recipients.</summary>
    [Fact]
    public async Task NudgeAsync_PushServiceThrowsForOneRecipient_OtherRecipientsStillReceiveNotification()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var senderHousemateId = Guid.NewGuid();
        var failingRecipientId = Guid.NewGuid();
        var successRecipientId = Guid.NewGuid();
        var date = new DateOnly(2025, 7, 15);
        SetupFailingAndSucceedingRecipients(householdId, senderHousemateId, failingRecipientId, successRecipientId);

        // Act.
        await _sut.NudgeAsync(householdId, senderHousemateId, date, new[] { failingRecipientId, successRecipientId }, NudgeMessageKey.PleaseAddAttendance, null);

        // Assert.
        VerifySentTo(successRecipientId, Times.Once());
    }

    /// <summary>When push service throws during nudge for one recipient, only that recipient is reported as failed.</summary>
    [Fact]
    public async Task NudgeAsync_PushServiceThrowsForOneRecipient_ReportsOnlyThatRecipientAsFailed()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var senderHousemateId = Guid.NewGuid();
        var failingRecipientId = Guid.NewGuid();
        var successRecipientId = Guid.NewGuid();
        var date = new DateOnly(2025, 7, 15);
        SetupFailingAndSucceedingRecipients(householdId, senderHousemateId, failingRecipientId, successRecipientId);

        // Act.
        var result = await _sut.NudgeAsync(householdId, senderHousemateId, date, new[] { failingRecipientId, successRecipientId }, NudgeMessageKey.PleaseAddAttendance, null);

        // Assert.
        new List<Guid> { failingRecipientId }
            .ToExpectedObject()
            .ShouldEqual(result!.Failures.Select(x => x.RecipientHousemateId).ToList());
    }

    /// <summary>A recipient without a subscription is skipped as not enabled, also when the type is disabled.</summary>
    [Fact]
    public async Task NudgeAsync_NoSubscriptionAndTypeDisabled_SkipsWithPushNotEnabled()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var senderHousemateId = Guid.NewGuid();
        var recipientId = Guid.NewGuid();

        SetupGetHousemate(householdId, senderHousemateId, CreateHousemate(householdId, senderHousemateId, "Alice"));
        SetupGetAllSubscriptions(householdId, new List<Domain.PushSubscription>());
        SetupGetAllPreferences(householdId, new List<NotificationPreferences>
        {
            CreatePreferences(householdId, recipientId, NotificationType.NudgeStandard),
        });

        // Act.
        var result = await _sut.NudgeAsync(householdId, senderHousemateId, new DateOnly(2025, 7, 15), new[] { recipientId }, NudgeMessageKey.PleaseAddAttendance, null);

        // Assert.
        new List<NudgeSkippedDto> { new(recipientId, NudgeSkipReasons.PushNotEnabled) }.ToExpectedObject().ShouldEqual(result!.Skipped);
    }

    /// <summary>A recipient with the nudge type disabled is skipped and receives nothing.</summary>
    [Fact]
    public async Task NudgeAsync_TypeDisabled_SkipsWithTypeDisabledAndDoesNotSend()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var senderHousemateId = Guid.NewGuid();
        var recipientId = Guid.NewGuid();

        SetupGetHousemate(householdId, senderHousemateId, CreateHousemate(householdId, senderHousemateId, "Alice"));
        SetupGetAllSubscriptions(householdId, new List<Domain.PushSubscription> { CreateSubscription(householdId, recipientId) });
        SetupGetAllPreferences(householdId, new List<NotificationPreferences>
        {
            CreatePreferences(householdId, recipientId, NotificationType.NudgeStandard),
        });
        SetupPushSend();

        // Act.
        var result = await _sut.NudgeAsync(householdId, senderHousemateId, new DateOnly(2025, 7, 15), new[] { recipientId }, NudgeMessageKey.PleaseAddAttendance, null);

        // Assert.
        new List<NudgeSkippedDto> { new(recipientId, NudgeSkipReasons.TypeDisabled) }.ToExpectedObject().ShouldEqual(result!.Skipped);
    }

    /// <summary>A custom message is classified as a custom nudge, so disabling the standard nudge type does not skip it.</summary>
    [Fact]
    public async Task NudgeAsync_CustomMessageWithStandardTypeDisabled_SendsNudge()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var senderHousemateId = Guid.NewGuid();
        var recipientId = Guid.NewGuid();

        SetupGetHousemate(householdId, senderHousemateId, CreateHousemate(householdId, senderHousemateId, "Alice"));
        SetupGetAllSubscriptions(householdId, new List<Domain.PushSubscription> { CreateSubscription(householdId, recipientId) });
        SetupGetAllPreferences(householdId, new List<NotificationPreferences>
        {
            CreatePreferences(householdId, recipientId, NotificationType.NudgeStandard),
        });
        SetupPushSend();

        // Act.
        await _sut.NudgeAsync(householdId, senderHousemateId, new DateOnly(2025, 7, 15), new[] { recipientId }, null, "Hello");

        // Assert.
        _pushNotificationServiceMock.Verify(
            x => x.SendAsync(It.Is<Domain.PushSubscription>(s => s.HousemateId == recipientId), It.IsAny<string>(), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    /// <summary>A recipient with two devices of which one fails is not reported as failed.</summary>
    [Fact]
    public async Task NudgeAsync_OneOfTwoDevicesFails_NoFailureReported()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var senderHousemateId = Guid.NewGuid();
        var recipientId = Guid.NewGuid();
        var failingDevice = CreateSubscription(householdId, recipientId, "https://push.example.com/failing");
        var workingDevice = CreateSubscription(householdId, recipientId, "https://push.example.com/working");

        SetupGetHousemate(householdId, senderHousemateId, CreateHousemate(householdId, senderHousemateId, "Alice"));
        SetupGetAllSubscriptions(householdId, new List<Domain.PushSubscription> { failingDevice, workingDevice });
        SetupGetAllPreferences(householdId, new List<NotificationPreferences>());
        _pushNotificationServiceMock
            .Setup(x => x.SendAsync(failingDevice, It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("Push failed."));
        _pushNotificationServiceMock
            .Setup(x => x.SendAsync(workingDevice, It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        // Act.
        var result = await _sut.NudgeAsync(householdId, senderHousemateId, new DateOnly(2025, 7, 15), new[] { recipientId }, null, "Hello");

        // Assert.
        Assert.Empty(result!.Failures);
    }

    /// <summary>A subscription with the matching endpoint is deleted.</summary>
    [Fact]
    public async Task UnsubscribeAsync_MatchingEndpoint_DeletesSubscription()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var housemateId = Guid.NewGuid();
        var subscription = CreateSubscription(householdId, housemateId);

        // Act.
        await _sut.UnsubscribeAsync(householdId, housemateId, subscription.Endpoint);

        // Assert.
        _pushSubscriptionRepositoryMock.Verify(
            x => x.DeleteByEndpointAsync(householdId, housemateId, subscription.Endpoint, It.IsAny<CancellationToken>()),
            Times.Once);
    }

    /// <summary>Unsubscribing deletes by the given endpoint only and never touches other subscriptions of the person.</summary>
    [Fact]
    public async Task UnsubscribeAsync_OtherDeviceEndpoint_DeletesOnlyThatEndpoint()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var housemateId = Guid.NewGuid();
        var otherEndpoint = "https://push.example.com/other-device";

        // Act.
        await _sut.UnsubscribeAsync(householdId, housemateId, otherEndpoint);

        // Assert.
        _pushSubscriptionRepositoryMock.Verify(
            x => x.DeleteByEndpointAsync(householdId, housemateId, otherEndpoint, It.IsAny<CancellationToken>()),
            Times.Once);
    }

    /// <summary>Unsubscribing never deletes all subscriptions of the person.</summary>
    [Fact]
    public async Task UnsubscribeAsync_OtherDeviceEndpoint_DoesNotDeleteAllSubscriptionsOfPerson()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var housemateId = Guid.NewGuid();
        var otherEndpoint = "https://push.example.com/other-device";

        // Act.
        await _sut.UnsubscribeAsync(householdId, housemateId, otherEndpoint);

        // Assert.
        _pushSubscriptionRepositoryMock.Verify(
            x => x.DeleteAllByPersonAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    /// <summary>Subscribing upserts the subscription of the device without reading or deleting other rows.</summary>
    [Fact]
    public async Task SubscribeAsync_NewEndpoint_UpsertsSubscription()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var housemateId = Guid.NewGuid();
        var expected = CreateSubscription(householdId, housemateId, Locale.En);

        // Act.
        await _sut.SubscribeAsync(householdId, housemateId, expected.Endpoint, expected.P256dhKey, expected.AuthKey, Locale.En);

        // Assert.
        _pushSubscriptionRepositoryMock.Verify(
            x => x.UpsertAsync(
                It.Is<Domain.PushSubscription>(s => s == expected),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    /// <summary>A recipient with the type of the change disabled receives nothing.</summary>
    [Fact]
    public async Task SendAutoNotificationsAsync_TypeDisabledForRecipient_SkipsThatRecipient()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        var disabledRecipientId = Guid.NewGuid();
        var enabledRecipientId = Guid.NewGuid();
        SetupDisabledAndEnabledRecipients(householdId, actorId, disabledRecipientId, enabledRecipientId);

        // Act.
        await _sut.SendAutoNotificationsAsync(householdId, actorId, DateOnly.FromDateTime(DateTime.UtcNow), TranslationKeys.HistoryAttendanceSet, """{"name":"Alice","status":"EatingIn"}""");

        // Assert.
        VerifySentTo(disabledRecipientId, Times.Never());
    }

    /// <summary>A recipient with the type enabled still receives the notification when another recipient disabled it.</summary>
    [Fact]
    public async Task SendAutoNotificationsAsync_TypeDisabledForRecipient_OtherRecipientStillReceives()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        var disabledRecipientId = Guid.NewGuid();
        var enabledRecipientId = Guid.NewGuid();
        SetupDisabledAndEnabledRecipients(householdId, actorId, disabledRecipientId, enabledRecipientId);

        // Act.
        await _sut.SendAutoNotificationsAsync(householdId, actorId, DateOnly.FromDateTime(DateTime.UtcNow), TranslationKeys.HistoryAttendanceSet, """{"name":"Alice","status":"EatingIn"}""");

        // Assert.
        VerifySentTo(enabledRecipientId, Times.Once());
    }

    /// <summary>The combined dish and dinner time notification reaches a recipient who only has the dinner time type enabled.</summary>
    [Fact]
    public async Task SendAutoNotificationsAsync_CombinedKeyWithDishDisabled_StillSendsForDinnerTime()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        var recipientId = Guid.NewGuid();

        SetupGetAllSubscriptions(householdId, new List<Domain.PushSubscription> { CreateSubscription(householdId, recipientId) });
        SetupGetAllPreferences(householdId, new List<NotificationPreferences>
        {
            CreatePreferences(householdId, recipientId, NotificationType.Dish),
        });
        SetupGetAllHousemates(householdId, new List<Housemate> { CreateHousemate(householdId, actorId, "Alice") });
        SetupPushSend();

        // Act.
        await _sut.SendAutoNotificationsAsync(householdId, actorId, DateOnly.FromDateTime(DateTime.UtcNow), TranslationKeys.HistoryDishAndDinnerTimeSet, """{"description":"Pizza","time":"18:00"}""");

        // Assert.
        VerifySentTo(recipientId, Times.Once());
    }

    /// <summary>A date after tomorrow does not reach a recipient with the default scope.</summary>
    [Fact]
    public async Task SendAutoNotificationsAsync_DateAfterTomorrow_DoesNotReachDefaultScopeRecipient()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        var defaultScopeRecipientId = Guid.NewGuid();
        var futureScopeRecipientId = Guid.NewGuid();
        SetupDefaultAndFutureScopeRecipients(householdId, actorId, defaultScopeRecipientId, futureScopeRecipientId);

        // Act.
        await _sut.SendAutoNotificationsAsync(householdId, actorId, DateOnly.FromDateTime(DateTime.UtcNow).AddDays(10), TranslationKeys.HistoryAttendanceSet, """{"name":"Alice","status":"EatingIn"}""");

        // Assert.
        VerifySentTo(defaultScopeRecipientId, Times.Never());
    }

    /// <summary>A date after tomorrow reaches a recipient whose scope for the type is today and future.</summary>
    [Fact]
    public async Task SendAutoNotificationsAsync_DateAfterTomorrow_ReachesFutureScopeRecipient()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        var defaultScopeRecipientId = Guid.NewGuid();
        var futureScopeRecipientId = Guid.NewGuid();
        SetupDefaultAndFutureScopeRecipients(householdId, actorId, defaultScopeRecipientId, futureScopeRecipientId);

        // Act.
        await _sut.SendAutoNotificationsAsync(householdId, actorId, DateOnly.FromDateTime(DateTime.UtcNow).AddDays(10), TranslationKeys.HistoryAttendanceSet, """{"name":"Alice","status":"EatingIn"}""");

        // Assert.
        VerifySentTo(futureScopeRecipientId, Times.Once());
    }

    /// <summary>A date in the past reaches nobody, even with the future scope.</summary>
    [Fact]
    public async Task SendAutoNotificationsAsync_DateInPast_SendsNothing()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        var recipientId = Guid.NewGuid();

        SetupGetAllSubscriptions(householdId, new List<Domain.PushSubscription> { CreateSubscription(householdId, recipientId) });
        SetupGetAllPreferences(householdId, new List<NotificationPreferences>
        {
            new(householdId, recipientId, new HashSet<NotificationType>(), new HashSet<NotificationType> { NotificationType.Attendance }),
        });
        SetupGetAllHousemates(householdId, new List<Housemate> { CreateHousemate(householdId, actorId, "Alice") });
        SetupPushSend();

        // Act.
        await _sut.SendAutoNotificationsAsync(householdId, actorId, DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-1), TranslationKeys.HistoryAttendanceSet, """{"name":"Alice","status":"EatingIn"}""");

        // Assert.
        VerifySentTo(recipientId, Times.Never());
    }

    /// <summary>Every device of a recipient receives the notification, in the locale of that device.</summary>
    [Fact]
    public async Task SendAutoNotificationsAsync_TwoDevices_EachDeviceReceivesBodyInItsLocale()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        var recipientId = Guid.NewGuid();
        var dutchDevice = CreateSubscription(householdId, recipientId, "https://push.example.com/dutch", Locale.Nl);
        var englishDevice = CreateSubscription(householdId, recipientId, "https://push.example.com/english", Locale.En);

        SetupGetAllSubscriptions(householdId, new List<Domain.PushSubscription> { dutchDevice, englishDevice });
        SetupGetAllPreferences(householdId, new List<NotificationPreferences>());
        SetupGetAllHousemates(householdId, new List<Housemate> { CreateHousemate(householdId, actorId, "Alice") });

        var capturedPayloads = new Dictionary<string, string>();
        _pushNotificationServiceMock
            .Setup(x => x.SendAsync(It.IsAny<Domain.PushSubscription>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Callback<Domain.PushSubscription, string, CancellationToken>((subscription, payload, _) =>
                capturedPayloads[subscription.Endpoint] = payload)
            .Returns(Task.CompletedTask);

        // Act.
        await _sut.SendAutoNotificationsAsync(householdId, actorId, DateOnly.FromDateTime(DateTime.UtcNow), TranslationKeys.HistoryAttendanceSet, """{"name":"Alice","status":"EatingIn"}""");

        // Assert.
        Assert.True(
            capturedPayloads["https://push.example.com/dutch"].Contains("Mee-eten")
            && capturedPayloads["https://push.example.com/english"].Contains("Eating in"));
    }

    /// <summary>Subscriptions are loaded once, no matter how many recipients there are.</summary>
    [Fact]
    public async Task SendAutoNotificationsAsync_TwoRecipients_LoadsSubscriptionsOnce()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        SetupTwoRecipientsWithoutPreferences(householdId, actorId);

        // Act.
        await _sut.SendAutoNotificationsAsync(householdId, actorId, DateOnly.FromDateTime(DateTime.UtcNow), TranslationKeys.HistoryAttendanceSet, """{"name":"Alice","status":"EatingIn"}""");

        // Assert.
        _pushSubscriptionRepositoryMock.Verify(x => x.GetAllAsync(householdId, It.IsAny<CancellationToken>()), Times.Once);
    }

    /// <summary>Preferences are loaded once, no matter how many recipients there are.</summary>
    [Fact]
    public async Task SendAutoNotificationsAsync_TwoRecipients_LoadsPreferencesOnce()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        SetupTwoRecipientsWithoutPreferences(householdId, actorId);

        // Act.
        await _sut.SendAutoNotificationsAsync(householdId, actorId, DateOnly.FromDateTime(DateTime.UtcNow), TranslationKeys.HistoryAttendanceSet, """{"name":"Alice","status":"EatingIn"}""");

        // Assert.
        _notificationPreferencesRepositoryMock.Verify(x => x.GetAllAsync(householdId, It.IsAny<CancellationToken>()), Times.Once);
    }

    /// <summary>A failing repository or an unmapped translation key is logged and never thrown to the save.</summary>
    [Fact]
    public async Task SendAutoNotificationsAsync_PreferencesRepositoryThrows_DoesNotThrow()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        SetupGetAllSubscriptions(householdId, new List<Domain.PushSubscription> { CreateSubscription(householdId, Guid.NewGuid()) });
        _notificationPreferencesRepositoryMock
            .Setup(x => x.GetAllAsync(householdId, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("Storage unavailable."));

        // Act.
        var exception = await Record.ExceptionAsync(() =>
            _sut.SendAutoNotificationsAsync(householdId, Guid.NewGuid(), DateOnly.FromDateTime(DateTime.UtcNow), TranslationKeys.HistoryAttendanceSet, string.Empty));

        // Assert.
        Assert.Null(exception);
    }

    /// <summary>A device that the push service reports as gone (410) during an automatic notification is deleted.</summary>
    [Fact]
    public async Task SendAutoNotificationsAsync_DeviceGone_DeletesThatSubscription()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        var recipientId = Guid.NewGuid();
        var goneDevice = CreateSubscription(householdId, recipientId, "https://push.example.com/gone");
        var workingDevice = CreateSubscription(householdId, recipientId, "https://push.example.com/working");
        SetupGoneAndWorkingDevice(householdId, actorId, goneDevice, workingDevice);

        // Act.
        await _sut.SendAutoNotificationsAsync(householdId, actorId, DateOnly.FromDateTime(DateTime.UtcNow), TranslationKeys.HistoryAttendanceSet, """{"name":"Alice","status":"EatingIn"}""");

        // Assert.
        _pushSubscriptionRepositoryMock.Verify(
            x => x.DeleteByEndpointAsync(householdId, recipientId, goneDevice.Endpoint, It.IsAny<CancellationToken>()),
            Times.Once);
    }

    /// <summary>A working device of the same recipient is not deleted when another device is gone.</summary>
    [Fact]
    public async Task SendAutoNotificationsAsync_DeviceGone_KeepsWorkingSubscription()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        var recipientId = Guid.NewGuid();
        var goneDevice = CreateSubscription(householdId, recipientId, "https://push.example.com/gone");
        var workingDevice = CreateSubscription(householdId, recipientId, "https://push.example.com/working");
        SetupGoneAndWorkingDevice(householdId, actorId, goneDevice, workingDevice);

        // Act.
        await _sut.SendAutoNotificationsAsync(householdId, actorId, DateOnly.FromDateTime(DateTime.UtcNow), TranslationKeys.HistoryAttendanceSet, """{"name":"Alice","status":"EatingIn"}""");

        // Assert.
        _pushSubscriptionRepositoryMock.Verify(
            x => x.DeleteByEndpointAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), workingDevice.Endpoint, It.IsAny<CancellationToken>()),
            Times.Never);
    }

    /// <summary>A device that the push service reports as not found (404) during a nudge is deleted.</summary>
    [Fact]
    public async Task NudgeAsync_DeviceNotFound_DeletesThatSubscription()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var senderHousemateId = Guid.NewGuid();
        var recipientId = Guid.NewGuid();
        var goneDevice = CreateSubscription(householdId, recipientId, "https://push.example.com/gone");

        SetupGetHousemate(householdId, senderHousemateId, CreateHousemate(householdId, senderHousemateId, "Alice"));
        SetupGetAllSubscriptions(householdId, new List<Domain.PushSubscription> { goneDevice });
        SetupGetAllPreferences(householdId, new List<NotificationPreferences>());
        SetupPushSendFailure(goneDevice, CreateWebPushException(HttpStatusCode.NotFound));

        // Act.
        await _sut.NudgeAsync(householdId, senderHousemateId, new DateOnly(2025, 7, 15), new[] { recipientId }, null, "Hello");

        // Assert.
        _pushSubscriptionRepositoryMock.Verify(
            x => x.DeleteByEndpointAsync(householdId, recipientId, goneDevice.Endpoint, It.IsAny<CancellationToken>()),
            Times.Once);
    }

    /// <summary>A server error from the push service does not delete the subscription.</summary>
    [Fact]
    public async Task NudgeAsync_DeviceServerError_KeepsSubscription()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var senderHousemateId = Guid.NewGuid();
        var recipientId = Guid.NewGuid();
        var device = CreateSubscription(householdId, recipientId, "https://push.example.com/device");

        SetupGetHousemate(householdId, senderHousemateId, CreateHousemate(householdId, senderHousemateId, "Alice"));
        SetupGetAllSubscriptions(householdId, new List<Domain.PushSubscription> { device });
        SetupGetAllPreferences(householdId, new List<NotificationPreferences>());
        SetupPushSendFailure(device, CreateWebPushException(HttpStatusCode.InternalServerError));

        // Act.
        await _sut.NudgeAsync(householdId, senderHousemateId, new DateOnly(2025, 7, 15), new[] { recipientId }, null, "Hello");

        // Assert.
        _pushSubscriptionRepositoryMock.Verify(
            x => x.DeleteByEndpointAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    /// <summary>A failing delivery to one recipient does not stop the automatic notification to the next recipient.</summary>
    [Fact]
    public async Task SendAutoNotificationsAsync_DeliveryFailsForOneRecipient_OtherRecipientStillReceives()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        var failingRecipientId = Guid.NewGuid();
        var workingRecipientId = Guid.NewGuid();
        var failingDevice = CreateSubscription(householdId, failingRecipientId, "https://push.example.com/failing");
        var workingDevice = CreateSubscription(householdId, workingRecipientId, "https://push.example.com/working");

        SetupGetAllSubscriptions(householdId, new List<Domain.PushSubscription> { failingDevice, workingDevice });
        SetupGetAllPreferences(householdId, new List<NotificationPreferences>());
        SetupGetAllHousemates(householdId, new List<Housemate> { CreateHousemate(householdId, actorId, "Alice") });
        SetupPushSendFailure(failingDevice, new Exception("Push failed."));
        SetupPushSend(workingDevice);

        // Act.
        await _sut.SendAutoNotificationsAsync(householdId, actorId, DateOnly.FromDateTime(DateTime.UtcNow), TranslationKeys.HistoryAttendanceSet, """{"name":"Alice","status":"EatingIn"}""");

        // Assert.
        VerifySentTo(workingRecipientId, Times.Once());
    }

    /// <summary>A cancelled save is not swallowed as a delivery failure.</summary>
    [Fact]
    public async Task SendAutoNotificationsAsync_CancellationRequested_Throws()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        using var cancellationTokenSource = new CancellationTokenSource();
        cancellationTokenSource.Cancel();
        _pushSubscriptionRepositoryMock
            .Setup(x => x.GetAllAsync(householdId, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new OperationCanceledException(cancellationTokenSource.Token));

        // Act.
        var exception = await Record.ExceptionAsync(() =>
            _sut.SendAutoNotificationsAsync(householdId, Guid.NewGuid(), DateOnly.FromDateTime(DateTime.UtcNow), TranslationKeys.HistoryAttendanceSet, string.Empty, cancellationTokenSource.Token));

        // Assert.
        Assert.IsAssignableFrom<OperationCanceledException>(exception);
    }

    /// <summary>Tomorrow reaches a recipient with the default scope.</summary>
    [Fact]
    public async Task SendAutoNotificationsAsync_DateTomorrow_ReachesDefaultScopeRecipient()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        var recipientId = Guid.NewGuid();

        SetupGetAllSubscriptions(householdId, new List<Domain.PushSubscription> { CreateSubscription(householdId, recipientId) });
        SetupGetAllPreferences(householdId, new List<NotificationPreferences>());
        SetupGetAllHousemates(householdId, new List<Housemate> { CreateHousemate(householdId, actorId, "Alice") });
        SetupPushSend();

        // Act.
        await _sut.SendAutoNotificationsAsync(householdId, actorId, DateOnly.FromDateTime(DateTime.UtcNow).AddDays(1), TranslationKeys.HistoryAttendanceSet, """{"name":"Alice","status":"EatingIn"}""");

        // Assert.
        VerifySentTo(recipientId, Times.Once());
    }

    /// <summary>Subscribing passes the locale and keys of the device to the repository.</summary>
    [Fact]
    public async Task SubscribeAsync_EnglishLocale_StoresLocaleAndKeys()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var housemateId = Guid.NewGuid();
        Domain.PushSubscription? captured = null;
        _pushSubscriptionRepositoryMock
            .Setup(x => x.UpsertAsync(It.IsAny<Domain.PushSubscription>(), It.IsAny<CancellationToken>()))
            .Callback<Domain.PushSubscription, CancellationToken>((subscription, _) => captured = subscription)
            .Returns(Task.CompletedTask);

        // Act.
        await _sut.SubscribeAsync(householdId, housemateId, "https://push.example.com/device", "p256dh", "auth", Locale.En);

        // Assert.
        new Domain.PushSubscription(housemateId, householdId, "https://push.example.com/device", "p256dh", "auth", Locale.En)
            .ToExpectedObject()
            .ShouldEqual(captured);
    }

    private void SetupGetHousemate(Guid householdId, Guid housemateId, Housemate? returns)
    {
        _housemateRepositoryMock
            .Setup(x => x.GetAsync(householdId, housemateId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(returns);
    }

    private void SetupGetAllPreferences(Guid householdId, List<NotificationPreferences> returns)
    {
        _notificationPreferencesRepositoryMock
            .Setup(x => x.GetAllAsync(householdId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(returns);
    }

    private void SetupGetAllSubscriptions(Guid householdId, List<Domain.PushSubscription> returns)
    {
        _pushSubscriptionRepositoryMock
            .Setup(x => x.GetAllAsync(householdId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(returns);
    }

    private void SetupGetAllHousemates(Guid householdId, List<Housemate> returns)
    {
        _housemateRepositoryMock
            .Setup(x => x.GetAllAsync(householdId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(returns);
    }

    private void SetupActorAndOtherHousemateSubscriptions(Guid householdId, Guid actorId, Guid otherHousemateId)
    {
        SetupGetAllSubscriptions(householdId, new List<Domain.PushSubscription>
        {
            CreateSubscription(householdId, actorId),
            CreateSubscription(householdId, otherHousemateId),
        });
        SetupGetAllPreferences(householdId, new List<NotificationPreferences>());
        SetupGetAllHousemates(householdId, new List<Housemate>
        {
            CreateHousemate(householdId, actorId, "Alice"),
            CreateHousemate(householdId, otherHousemateId, "Bob"),
        });
        SetupPushSend();
    }

    private void SetupTwoRecipientsWithLocales(Guid householdId, Guid actorId, Guid dutchRecipientId, Guid englishRecipientId)
    {
        SetupGetAllSubscriptions(householdId, new List<Domain.PushSubscription>
        {
            CreateSubscription(householdId, dutchRecipientId, Locale.Nl),
            CreateSubscription(householdId, englishRecipientId, Locale.En),
        });
        SetupGetAllPreferences(householdId, new List<NotificationPreferences>());
        SetupGetAllHousemates(householdId, new List<Housemate>
        {
            CreateHousemate(householdId, actorId, "Alice"),
            CreateHousemate(householdId, dutchRecipientId, "Bob"),
            CreateHousemate(householdId, englishRecipientId, "Charlie"),
        });
        SetupPushSend();
    }

    private void SetupGuidNameScenario(Guid householdId, Guid actorId, Guid subjectHousemateId, Guid recipientId)
    {
        SetupGetAllSubscriptions(householdId, new List<Domain.PushSubscription> { CreateSubscription(householdId, recipientId, Locale.En) });
        SetupGetAllPreferences(householdId, new List<NotificationPreferences>());
        SetupGetAllHousemates(householdId, new List<Housemate>
        {
            CreateHousemate(householdId, actorId, "Alice"),
            CreateHousemate(householdId, subjectHousemateId, "Bob"),
            CreateHousemate(householdId, recipientId, "Charlie"),
        });
    }

    private void SetupNudgeToDutchAndEnglishRecipients(Guid householdId, Guid senderHousemateId, Guid dutchRecipientId, Guid englishRecipientId)
    {
        SetupGetHousemate(householdId, senderHousemateId, CreateHousemate(householdId, senderHousemateId, "Alice"));
        SetupGetAllSubscriptions(householdId, new List<Domain.PushSubscription>
        {
            CreateSubscription(householdId, dutchRecipientId, Locale.Nl),
            CreateSubscription(householdId, englishRecipientId, Locale.En),
        });
        SetupGetAllPreferences(householdId, new List<NotificationPreferences>());
    }

    private Dictionary<Guid, string> SetupCapturePayloadsByHousemate()
    {
        var capturedPayloads = new Dictionary<Guid, string>();
        _pushNotificationServiceMock
            .Setup(x => x.SendAsync(It.IsAny<Domain.PushSubscription>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Callback<Domain.PushSubscription, string, CancellationToken>((subscription, payload, _) =>
                capturedPayloads[subscription.HousemateId] = payload)
            .Returns(Task.CompletedTask);

        return capturedPayloads;
    }

    private void SetupFailingAndSucceedingRecipients(Guid householdId, Guid senderHousemateId, Guid failingRecipientId, Guid successRecipientId)
    {
        SetupGetHousemate(householdId, senderHousemateId, CreateHousemate(householdId, senderHousemateId, "Alice"));
        SetupGetAllSubscriptions(householdId, new List<Domain.PushSubscription>
        {
            CreateSubscription(householdId, failingRecipientId),
            CreateSubscription(householdId, successRecipientId),
        });
        SetupGetAllPreferences(householdId, new List<NotificationPreferences>());
        _pushNotificationServiceMock
            .Setup(x => x.SendAsync(It.Is<Domain.PushSubscription>(s => s.HousemateId == failingRecipientId), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("Push failed."));
        _pushNotificationServiceMock
            .Setup(x => x.SendAsync(It.Is<Domain.PushSubscription>(s => s.HousemateId == successRecipientId), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
    }

    private void SetupTwoRecipientsWithoutPreferences(Guid householdId, Guid actorId)
    {
        SetupGetAllSubscriptions(householdId, new List<Domain.PushSubscription>
        {
            CreateSubscription(householdId, Guid.NewGuid()),
            CreateSubscription(householdId, Guid.NewGuid()),
        });
        SetupGetAllPreferences(householdId, new List<NotificationPreferences>());
        SetupGetAllHousemates(householdId, new List<Housemate> { CreateHousemate(householdId, actorId, "Alice") });
        SetupPushSend();
    }

    private void SetupGoneAndWorkingDevice(Guid householdId, Guid actorId, Domain.PushSubscription goneDevice, Domain.PushSubscription workingDevice)
    {
        SetupGetAllSubscriptions(householdId, new List<Domain.PushSubscription> { goneDevice, workingDevice });
        SetupGetAllPreferences(householdId, new List<NotificationPreferences>());
        SetupGetAllHousemates(householdId, new List<Housemate> { CreateHousemate(householdId, actorId, "Alice") });
        SetupPushSendFailure(goneDevice, CreateWebPushException(HttpStatusCode.Gone));
        SetupPushSend(workingDevice);
    }

    private void SetupDefaultAndFutureScopeRecipients(Guid householdId, Guid actorId, Guid defaultScopeRecipientId, Guid futureScopeRecipientId)
    {
        SetupGetAllSubscriptions(householdId, new List<Domain.PushSubscription>
        {
            CreateSubscription(householdId, defaultScopeRecipientId),
            CreateSubscription(householdId, futureScopeRecipientId),
        });
        SetupGetAllPreferences(householdId, new List<NotificationPreferences>
        {
            new(householdId, futureScopeRecipientId, new HashSet<NotificationType>(), new HashSet<NotificationType> { NotificationType.Attendance }),
        });
        SetupGetAllHousemates(householdId, new List<Housemate> { CreateHousemate(householdId, actorId, "Alice") });
        SetupPushSend();
    }

    private void SetupDisabledAndEnabledRecipients(Guid householdId, Guid actorId, Guid disabledRecipientId, Guid enabledRecipientId)
    {
        SetupGetAllSubscriptions(householdId, new List<Domain.PushSubscription>
        {
            CreateSubscription(householdId, disabledRecipientId),
            CreateSubscription(householdId, enabledRecipientId),
        });
        SetupGetAllPreferences(householdId, new List<NotificationPreferences>
        {
            CreatePreferences(householdId, disabledRecipientId, NotificationType.Attendance),
        });
        SetupGetAllHousemates(householdId, new List<Housemate> { CreateHousemate(householdId, actorId, "Alice") });
        SetupPushSend();
    }

    private void SetupPushSend()
    {
        _pushNotificationServiceMock
            .Setup(x => x.SendAsync(It.IsAny<Domain.PushSubscription>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
    }

    private void SetupPushSend(Domain.PushSubscription subscription)
    {
        _pushNotificationServiceMock
            .Setup(x => x.SendAsync(subscription, It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
    }

    private void SetupPushSendFailure(Domain.PushSubscription subscription, Exception exception)
    {
        _pushNotificationServiceMock
            .Setup(x => x.SendAsync(subscription, It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(exception);
    }

    private void VerifySentTo(Guid housemateId, Times times)
    {
        _pushNotificationServiceMock.Verify(
            x => x.SendAsync(It.Is<Domain.PushSubscription>(s => s.HousemateId == housemateId), It.IsAny<string>(), It.IsAny<CancellationToken>()),
            times);
    }

    private static WebPushException CreateWebPushException(HttpStatusCode statusCode) =>
        new("Push service error.", new WebPush.PushSubscription(), new HttpResponseMessage(statusCode));

    private static Housemate CreateHousemate(Guid householdId, Guid housemateId, string name) =>
        new(housemateId, householdId, name, HousemateColors.Palette[0], false);

    private static NotificationPreferences CreatePreferences(Guid householdId, Guid personId, NotificationType disabledType) =>
        new(householdId, personId, new HashSet<NotificationType> { disabledType }, new HashSet<NotificationType>());

    private static Domain.PushSubscription CreateSubscription(Guid householdId, Guid housemateId, string endpoint, Locale locale) =>
        new(housemateId, householdId, endpoint, "p256dhKey", "authKey", locale);

    private static Domain.PushSubscription CreateSubscription(Guid householdId, Guid housemateId, string endpoint) =>
        new(housemateId, householdId, endpoint, "p256dhKey", "authKey", Locale.Nl);

    private static Domain.PushSubscription CreateSubscription(Guid householdId, Guid housemateId) =>
        new(housemateId, householdId, "https://push.example.com/endpoint", "p256dhKey", "authKey", Locale.Nl);

    private static Domain.PushSubscription CreateSubscription(Guid householdId, Guid housemateId, Locale locale) =>
        new(housemateId, householdId, "https://push.example.com/endpoint", "p256dhKey", "authKey", locale);
}
