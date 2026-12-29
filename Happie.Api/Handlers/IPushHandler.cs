using Happie.Api.Results;
using Happie.Shared.Contracts;
using Happie.Shared.Domain;

namespace Happie.Api.Handlers;

/// <summary>Handles push subscription and nudge operations.</summary>
public interface IPushHandler
{
    /// <summary>
    /// Stores the push subscription of one device for the given person. A person can have several
    /// subscriptions, one per endpoint. Subscribing again with the same endpoint replaces the stored
    /// row, including a row of another person on the same endpoint.
    /// </summary>
    Task SubscribeAsync(Guid householdId, Guid housemateId, string endpoint, string p256dhKey, string authKey, Locale locale, CancellationToken ct = default);

    /// <summary>
    /// Removes the push subscription of the given person for the given endpoint only.
    /// Subscriptions of other devices of the same person, and rows of other people on that endpoint, are kept.
    /// Does nothing when no such subscription exists.
    /// </summary>
    Task UnsubscribeAsync(Guid householdId, Guid housemateId, string endpoint, CancellationToken ct = default);

    /// <summary>
    /// Sends a nudge push notification to the specified recipients for the given date.
    /// Returns per-recipient failures; delivery to other recipients continues even when one fails.
    /// Returns null when validation fails (invalid message combination or length).
    /// </summary>
    Task<NudgeResult?> NudgeAsync(Guid householdId, Guid senderHousemateId, DateOnly date, IReadOnlyList<Guid> recipientIds, NudgeMessageKey? predefinedMessageKey, string? message, CancellationToken ct = default);

    /// <summary>
    /// Sends automatic push notifications after a day plan change for today or a later date.
    /// A recipient is any person except the actor with at least one subscription and at least one notification type
    /// of the change that is enabled with the date inside the date scope of that type. Every device of a recipient receives it.
    /// Push failures are logged but never thrown, so they do not interrupt the save.
    /// </summary>
    Task SendAutoNotificationsAsync(Guid householdId, Guid actorHousemateId, DateOnly date, string translationKey, string parameters, CancellationToken cancellationToken = default);
}
