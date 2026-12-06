using Happie.Api.Domain;
using Happie.Api.Services;

namespace Happie.Api.IntegrationTests.Infrastructure;

/// <summary>A push notification service that records every delivery instead of sending it.</summary>
internal class RecordingPushNotificationService : IPushNotificationService
{
    /// <summary>The deliveries in the order they were made.</summary>
    public List<(PushSubscription Subscription, string Payload)> Deliveries { get; } = new();

    /// <inheritdoc/>
    public Task SendAsync(PushSubscription subscription, string payload, CancellationToken ct = default)
    {
        Deliveries.Add((subscription, payload));
        return Task.CompletedTask;
    }
}
