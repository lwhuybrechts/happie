using System.Net;
using Happie.Api.Domain;
using Happie.Api.Infrastructure.Repositories;
using Microsoft.Extensions.Logging;
using WebPush;

namespace Happie.Api.Services;

/// <summary>Sends a push message to every device of one person and cleans up subscriptions that are gone.</summary>
public class PushDispatcher : IPushDispatcher
{
    private readonly IPushNotificationService _pushNotificationService;
    private readonly IPushSubscriptionRepository _pushSubscriptionRepository;
    private readonly ILogger<PushDispatcher> _logger;

    /// <summary>Initializes a new instance of <see cref="PushDispatcher"/>.</summary>
    public PushDispatcher(
        IPushNotificationService pushNotificationService,
        IPushSubscriptionRepository pushSubscriptionRepository,
        ILogger<PushDispatcher> logger)
    {
        _pushNotificationService = pushNotificationService;
        _pushSubscriptionRepository = pushSubscriptionRepository;
        _logger = logger;
    }

    /// <inheritdoc/>
    public async Task<PushDispatchResult> SendToDevicesAsync(
        IReadOnlyList<Domain.PushSubscription> subscriptions,
        Func<Domain.PushSubscription, string> payloadFactory,
        CancellationToken cancellationToken = default)
    {
        var succeededCount = 0;
        var failedCount = 0;
        string? firstErrorMessage = null;

        foreach (var subscription in subscriptions)
        {
            try
            {
                await _pushNotificationService.SendAsync(subscription, payloadFactory(subscription), cancellationToken);
                succeededCount++;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                failedCount++;
                firstErrorMessage ??= exception.Message;
                _logger.LogWarning(exception, "Failed to deliver a push message to a device of housemate {HousemateId}.", subscription.HousemateId);

                if (IsGone(exception))
                    await DeleteGoneSubscriptionAsync(subscription, cancellationToken);
            }
        }

        return new PushDispatchResult(succeededCount, failedCount, firstErrorMessage);
    }

    /// <summary>Determines whether the push service reported the subscription as gone (404 or 410).</summary>
    private static bool IsGone(Exception exception) =>
        exception is WebPushException webPushException
        && webPushException.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Gone;

    /// <summary>Deletes a subscription the push service no longer knows. A failing delete is logged only.</summary>
    private async Task DeleteGoneSubscriptionAsync(Domain.PushSubscription subscription, CancellationToken cancellationToken)
    {
        try
        {
            await _pushSubscriptionRepository.DeleteByEndpointAsync(
                subscription.HouseholdId, subscription.HousemateId, subscription.Endpoint, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            _logger.LogWarning(exception, "Failed to delete a gone push subscription of housemate {HousemateId}.", subscription.HousemateId);
        }
    }
}
