using System.Net;
using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;
using Happie.Api.Domain;
using Happie.Api.Infrastructure.Repositories;
using Happie.Api.Services;
using Happie.Shared.Domain;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using WebPush;
using PushSubscription = Happie.Api.Domain.PushSubscription;

namespace Happie.Api.Tests.Services;

/// <summary>Property-based tests for <see cref="PushDispatcher"/>.</summary>
public class PushDispatcherPropertyTests
{
    private const int MaximumDeviceCount = 6;

    private readonly Mock<IPushNotificationService> _pushNotificationServiceMock = new();

    private readonly Mock<IPushSubscriptionRepository> _pushSubscriptionRepositoryMock = new();

    private readonly PushDispatcher _sut;

    public PushDispatcherPropertyTests()
    {
        _sut = new PushDispatcher(
            _pushNotificationServiceMock.Object,
            _pushSubscriptionRepositoryMock.Object,
            NullLogger<PushDispatcher>.Instance);
    }

    /// <summary>
    /// For any set of devices of a person and any pattern of per-device delivery failures, the dispatcher attempts
    /// delivery to every device, the person counts as failed exactly when every attempt failed, and a device that
    /// the push service reports as gone (404 or 410) is deleted.
    /// **Validates: Requirements 5.8, 5.9, 8.6, 8.7**
    /// </summary>
    // Feature: push-notification-settings, Property 6: Delivery fan-out and resilience
    [Property(MaxTest = 100)]
    public Property SendToDevicesAsync_AnyFailurePattern_AttemptsEveryDeviceAndFailsOnlyWhenAllFail()
    {
        return Prop.ForAll(
            PatternArb(),
            async outcomes =>
            {
                // Arrange.
                _pushNotificationServiceMock.Reset();
                _pushSubscriptionRepositoryMock.Reset();
                var householdId = Guid.NewGuid();
                var housemateId = Guid.NewGuid();
                var subscriptions = CreateSubscriptions(householdId, housemateId, outcomes.Count);
                SetupSendAsync(subscriptions, outcomes);

                // Act.
                var result = await _sut.SendToDevicesAsync(subscriptions, x => $"payload-{x.Endpoint}");

                // Assert.
                var expectedFailedCount = outcomes.Count(x => x != DeviceOutcome.Succeeds);
                var expectedGoneEndpoints = subscriptions
                    .Where((_, index) => outcomes[index] is DeviceOutcome.NotFound or DeviceOutcome.Gone)
                    .Select(x => x.Endpoint)
                    .ToList();

                var everyDeviceAttempted = subscriptions.All(x => WasAttempted(x));
                var countsMatch = result.SucceededCount == outcomes.Count - expectedFailedCount
                    && result.FailedCount == expectedFailedCount;
                var failedIffAllFailed = result.AllFailed == (outcomes.Count > 0 && expectedFailedCount == outcomes.Count);
                var deletedEndpoints = GetDeletedEndpoints();
                var onlyGoneDeleted = deletedEndpoints.OrderBy(x => x).SequenceEqual(expectedGoneEndpoints.OrderBy(x => x));

                return (everyDeviceAttempted && countsMatch && failedIffAllFailed && onlyGoneDeleted)
                    .Label($"Outcomes=[{string.Join(", ", outcomes)}], result={result}, attempted={everyDeviceAttempted}, " +
                        $"deleted={deletedEndpoints.Count}, expectedDeleted={expectedGoneEndpoints.Count}");
            });
    }

    private bool WasAttempted(PushSubscription subscription)
    {
        try
        {
            _pushNotificationServiceMock.Verify(
                x => x.SendAsync(subscription, $"payload-{subscription.Endpoint}", It.IsAny<CancellationToken>()),
                Times.Once);
            return true;
        }
        catch (MockException)
        {
            return false;
        }
    }

    private List<string> GetDeletedEndpoints() =>
        _pushSubscriptionRepositoryMock.Invocations
            .Where(x => x.Method.Name == nameof(IPushSubscriptionRepository.DeleteByEndpointAsync))
            .Select(x => (string)x.Arguments[2])
            .ToList();

    private void SetupSendAsync(IReadOnlyList<PushSubscription> subscriptions, IReadOnlyList<DeviceOutcome> outcomes)
    {
        for (var index = 0; index < subscriptions.Count; index++)
        {
            var subscription = subscriptions[index];
            var setup = _pushNotificationServiceMock
                .Setup(x => x.SendAsync(subscription, It.IsAny<string>(), It.IsAny<CancellationToken>()));

            switch (outcomes[index])
            {
                case DeviceOutcome.Succeeds:
                    setup.Returns(Task.CompletedTask);
                    break;
                case DeviceOutcome.Fails:
                    setup.ThrowsAsync(new InvalidOperationException("Device failed."));
                    break;
                case DeviceOutcome.NotFound:
                    setup.ThrowsAsync(CreateWebPushException(HttpStatusCode.NotFound));
                    break;
                case DeviceOutcome.Gone:
                    setup.ThrowsAsync(CreateWebPushException(HttpStatusCode.Gone));
                    break;
                default:
                    throw new InvalidOperationException($"Unhandled outcome {outcomes[index]}.");
            }
        }
    }

    private static WebPushException CreateWebPushException(HttpStatusCode statusCode) =>
        new("Push service error.", new WebPush.PushSubscription(), new HttpResponseMessage(statusCode));

    private static List<PushSubscription> CreateSubscriptions(Guid householdId, Guid housemateId, int count) =>
        Enumerable.Range(0, count)
            .Select(x => new PushSubscription(housemateId, householdId, $"https://push.example/{x}", "p256dh", "auth", Locale.En))
            .ToList();

    private static Arbitrary<List<DeviceOutcome>> PatternArb()
    {
        // Zero devices is included, and the outcome weights make all-failed and all-succeeded patterns common.
        var outcomeGen = Gen.Elements(DeviceOutcome.Succeeds, DeviceOutcome.Fails, DeviceOutcome.NotFound, DeviceOutcome.Gone);
        var gen = Gen.Choose(0, MaximumDeviceCount).SelectMany(count =>
            Gen.ListOf(outcomeGen, count).Select(x => x.ToList()));

        return Arb.From(gen);
    }

    private enum DeviceOutcome
    {
        Succeeds,
        Fails,
        NotFound,
        Gone,
    }
}
