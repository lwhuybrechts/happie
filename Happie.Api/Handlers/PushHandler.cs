using System.Globalization;
using System.Text.Json;
using Happie.Api.Domain;
using Happie.Api.Infrastructure.Repositories;
using Happie.Api.Results;
using Happie.Api.Services;
using Happie.Shared.Contracts;
using Happie.Shared.Domain;
using Happie.Shared.Resources;
using Microsoft.Extensions.Logging;

namespace Happie.Api.Handlers;

/// <summary>Handles push subscription and nudge operations.</summary>
public class PushHandler : IPushHandler
{
    private readonly IPushSubscriptionRepository _pushSubscriptionRepository;
    private readonly IHousemateRepository _housemateRepository;
    private readonly INotificationPreferencesRepository _notificationPreferencesRepository;
    private readonly IPushNotificationService _pushNotificationService;
    private readonly IPushDispatcher _pushDispatcher;
    private readonly SharedStringResolver _sharedStringResolver;
    private readonly ILogger<PushHandler> _logger;

    /// <summary>Initializes a new instance of <see cref="PushHandler"/>.</summary>
    public PushHandler(
        IPushSubscriptionRepository pushSubscriptionRepository,
        IHousemateRepository housemateRepository,
        INotificationPreferencesRepository notificationPreferencesRepository,
        IPushNotificationService pushNotificationService,
        IPushDispatcher pushDispatcher,
        SharedStringResolver sharedStringResolver,
        ILogger<PushHandler> logger)
    {
        _pushSubscriptionRepository = pushSubscriptionRepository;
        _housemateRepository = housemateRepository;
        _notificationPreferencesRepository = notificationPreferencesRepository;
        _pushNotificationService = pushNotificationService;
        _pushDispatcher = pushDispatcher;
        _sharedStringResolver = sharedStringResolver;
        _logger = logger;
    }

    /// <inheritdoc/>
    public async Task SubscribeAsync(Guid householdId, Guid housemateId, string endpoint, string p256dhKey, string authKey, Locale locale, CancellationToken ct = default)
    {
        // The repository replaces another person's row on the same endpoint.
        var subscription = new Domain.PushSubscription(housemateId, householdId, endpoint, p256dhKey, authKey, locale);
        await _pushSubscriptionRepository.UpsertAsync(subscription, ct);
    }

    /// <inheritdoc/>
    public async Task UnsubscribeAsync(Guid householdId, Guid housemateId, string endpoint, CancellationToken ct = default)
    {
        // Only the subscription of the device that signs out is removed.
        await _pushSubscriptionRepository.DeleteByEndpointAsync(householdId, housemateId, endpoint, ct);
    }

    /// <inheritdoc/>
    public async Task<NudgeResult?> NudgeAsync(
        Guid householdId,
        Guid senderHousemateId,
        DateOnly date,
        IReadOnlyList<Guid> recipientIds,
        NudgeMessageKey? predefinedMessageKey,
        string? message,
        CancellationToken ct = default)
    {
        // Validate XOR: exactly one of predefinedMessageKey or message must be set.
        var hasPredefined = predefinedMessageKey.HasValue && predefinedMessageKey.Value != NudgeMessageKey.Custom;
        var hasMessage = message is not null;

        if (hasPredefined == hasMessage)
            return null;

        // Validate custom message length.
        if (hasMessage)
        {
            var trimmed = message!.Trim();
            if (trimmed.Length == 0 || trimmed.Length > 20)
                return null;

            message = trimmed;
        }

        // Fetch sender name for the payload.
        var sender = await _housemateRepository.GetAsync(householdId, senderHousemateId, ct);
        var senderName = sender?.Name ?? string.Empty;

        // A custom message is a Nudge_Custom, a predefined message is a Nudge_Standard.
        var notificationType = hasMessage ? NotificationType.NudgeCustom : NotificationType.NudgeStandard;

        // Load the subscriptions and preferences of the household once.
        var subscriptionsByPerson = (await _pushSubscriptionRepository.GetAllAsync(householdId, ct))
            .GroupBy(x => x.HousemateId)
            .ToDictionary(x => x.Key, x => (IReadOnlyList<Domain.PushSubscription>)x.ToList());
        var preferencesByPerson = (await _notificationPreferencesRepository.GetAllAsync(householdId, ct))
            .ToDictionary(x => x.PersonId);

        // Dispatch push to each recipient.
        var failures = new List<NudgeFailureDto>();
        var skipped = new List<NudgeSkippedDto>();

        foreach (var recipientId in recipientIds)
        {
            // No subscription wins over a disabled type.
            if (!subscriptionsByPerson.TryGetValue(recipientId, out var subscriptions) || subscriptions.Count == 0)
            {
                skipped.Add(new NudgeSkippedDto(recipientId, NudgeSkipReasons.PushNotEnabled));
                continue;
            }

            var isEnabled = !preferencesByPerson.TryGetValue(recipientId, out var preferences) || preferences.IsEnabled(notificationType);
            if (!isEnabled)
            {
                skipped.Add(new NudgeSkippedDto(recipientId, NudgeSkipReasons.TypeDisabled));
                continue;
            }

            // Resolve message text in the locale of each device.
            var dispatchResult = await _pushDispatcher.SendToDevicesAsync(
                subscriptions,
                x => BuildNudgePayload(
                    senderName,
                    date,
                    hasMessage ? message! : ResolveNudgeMessage(predefinedMessageKey!.Value, x.Locale, date),
                    householdId),
                ct);

            // A recipient only counts as failed when every device failed.
            if (dispatchResult.AllFailed)
            {
                _logger.LogWarning("Failed to deliver nudge to housemate {HousemateId}: {ErrorMessage}", recipientId, dispatchResult.FirstErrorMessage);
                failures.Add(new NudgeFailureDto(recipientId, dispatchResult.FirstErrorMessage ?? string.Empty));
            }
        }

        return new NudgeResult(failures, skipped);
    }

    /// <inheritdoc/>
    public async Task SendAutoNotificationsAsync(Guid householdId, Guid actorHousemateId, DateOnly date, string translationKey, string parameters, CancellationToken cancellationToken = default)
    {
        try
        {
            await SendAutoNotificationsCoreAsync(householdId, actorHousemateId, date, translationKey, parameters, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            // A failing notification must never interrupt or roll back the save.
            _logger.LogWarning(exception, "Failed to send auto-notifications for household {HouseholdId}.", householdId);
        }
    }

    /// <summary>Selects the recipients of an automatic notification and dispatches it to every device of each recipient.</summary>
    private async Task SendAutoNotificationsCoreAsync(Guid householdId, Guid actorHousemateId, DateOnly date, string translationKey, string parameters, CancellationToken cancellationToken)
    {
        var types = NotificationTypeResolver.Resolve(translationKey);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        // Load the subscriptions and preferences of the household once.
        var subscriptionsByPerson = (await _pushSubscriptionRepository.GetAllAsync(householdId, cancellationToken))
            .Where(x => x.HousemateId != actorHousemateId)
            .GroupBy(x => x.HousemateId)
            .ToList();
        var preferencesByPerson = (await _notificationPreferencesRepository.GetAllAsync(householdId, cancellationToken))
            .ToDictionary(x => x.PersonId);

        // A recipient needs at least one covered type that is enabled with the date inside the scope of that type.
        var recipientGroups = subscriptionsByPerson
            .Where(group =>
            {
                var preferences = preferencesByPerson.GetValueOrDefault(group.Key) ?? NotificationPreferences.CreateDefault(householdId, group.Key);
                return types.Any(type => preferences.IsEnabled(type)
                    && DateScopeEvaluator.IsInScope(preferences.GetDateScope(type), date, today));
            })
            .ToList();

        if (recipientGroups.Count == 0)
            return;

        // Fetch actor name and all housemates for resolving IDs in parameters.
        var housemates = await _housemateRepository.GetAllAsync(householdId, cancellationToken);
        var housemateById = housemates.ToDictionary(x => x.Id);
        var actorName = housemateById.TryGetValue(actorHousemateId, out var actor) ? actor.Name : string.Empty;

        // Resolve housemate IDs in parameters to current names before rendering notifications.
        var resolvedParameters = ParameterNameResolver.Resolve(parameters, housemateById);

        foreach (var group in recipientGroups)
        {
            // Render the body in the locale of each device.
            var dispatchResult = await _pushDispatcher.SendToDevicesAsync(
                group.ToList(),
                x =>
                {
                    var body = _sharedStringResolver.Resolve(translationKey, resolvedParameters, x.Locale);

                    // Prepend localized date prefix.
                    var datePrefix = ResolveDatePrefix(date, today, x.Locale);
                    if (datePrefix is not null)
                        body = $"{datePrefix}: {body}";

                    return BuildAutoNotificationPayload(actorName, date, body, householdId);
                },
                cancellationToken);

            if (dispatchResult.AllFailed)
                _logger.LogWarning("Failed to deliver auto-notification to housemate {HousemateId}: {ErrorMessage}", group.Key, dispatchResult.FirstErrorMessage);
        }
    }

    /// <summary>Resolves the localized date prefix for a push notification (today or tomorrow).</summary>
    private string? ResolveDatePrefix(DateOnly date, DateOnly today, Locale locale)
    {
        if (date == today)
            return _sharedStringResolver.Resolve(TranslationKeys.PushDateToday, (Dictionary<string, string>?)null, locale);

        if (date == today.AddDays(1))
            return _sharedStringResolver.Resolve(TranslationKeys.PushDateTomorrow, (Dictionary<string, string>?)null, locale);

        return null;
    }

    /// <summary>Resolves a predefined nudge message key to a localized string using the shared resolver.</summary>
    private string ResolveNudgeMessage(NudgeMessageKey key, Locale locale, DateOnly date)
    {
        var nudgeKey = key switch
        {
            NudgeMessageKey.PleaseAddAttendance => TranslationKeys.NudgePleaseAddAttendance,
            NudgeMessageKey.WhatWouldYouLikeToEat => TranslationKeys.NudgeWhatWouldYouLikeToEat,
            NudgeMessageKey.DinnerSoonWhatsYourPlan => TranslationKeys.NudgeDinnerSoonWhatsYourPlan,
            _ => throw new InvalidOperationException($"Unhandled {nameof(NudgeMessageKey)}: {key}"),
        };

        var parameters = new Dictionary<string, string>
        {
            ["date"] = FormatDateForLocale(date, locale)
        };

        return _sharedStringResolver.Resolve(nudgeKey, parameters, locale);
    }

    /// <summary>Formats a date according to the target locale convention.</summary>
    private static string FormatDateForLocale(DateOnly date, Locale locale) =>
        locale switch
        {
            Locale.Nl => date.ToString("d MMMM", new CultureInfo("nl-NL")),
            Locale.En => date.ToString("MMMM d", new CultureInfo("en-US")),
            _ => throw new InvalidOperationException($"Unhandled {nameof(Locale)}: {locale}"),
        };

    /// <summary>Builds the JSON payload for a nudge push notification.</summary>
    private static string BuildNudgePayload(string senderName, DateOnly date, string body, Guid householdId)
    {
        var payload = new
        {
            title = senderName,
            body,
            data = new { url = $"/day/{date:yyyy-MM-dd}", householdId = householdId.ToString() },
        };

        return JsonSerializer.Serialize(payload);
    }

    /// <summary>Builds the JSON payload for an automatic day plan change notification.</summary>
    private static string BuildAutoNotificationPayload(string actorName, DateOnly date, string changeDescription, Guid householdId)
    {
        var payload = new
        {
            title = actorName,
            body = changeDescription,
            data = new { url = $"/day/{date:yyyy-MM-dd}", householdId = householdId.ToString() },
        };

        return JsonSerializer.Serialize(payload);
    }
}
