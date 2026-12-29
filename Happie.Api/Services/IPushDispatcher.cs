using Happie.Api.Domain;

namespace Happie.Api.Services;

/// <summary>Sends a push message to every device of one person.</summary>
public interface IPushDispatcher
{
    /// <summary>
    /// Sends a payload to each of the given subscriptions, which belong to one person.
    /// A failing device does not stop delivery to the others. A subscription the push service
    /// reports as gone (404 or 410) is deleted. Never throws for a delivery failure.
    /// </summary>
    /// <param name="subscriptions">The subscriptions of one person.</param>
    /// <param name="payloadFactory">Builds the payload for one device, for example in the locale of that device.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    Task<PushDispatchResult> SendToDevicesAsync(
        IReadOnlyList<PushSubscription> subscriptions,
        Func<PushSubscription, string> payloadFactory,
        CancellationToken cancellationToken = default);
}
