using Happie.Api.Domain;
using Happie.Api.Infrastructure.Repositories;
using Happie.Shared.Contracts;
using Happie.Shared.Domain;

namespace Happie.Api.Handlers;

/// <summary>Handles reading and updating the push notification preferences of a person.</summary>
public class NotificationPreferencesHandler : INotificationPreferencesHandler
{
    private readonly INotificationPreferencesRepository _repository;

    /// <summary>Initializes a new instance of <see cref="NotificationPreferencesHandler"/>.</summary>
    public NotificationPreferencesHandler(INotificationPreferencesRepository repository)
    {
        _repository = repository;
    }

    /// <inheritdoc />
    public async Task<NotificationPreferencesResponse> GetAsync(Guid householdId, Guid personId, CancellationToken cancellationToken = default)
    {
        var preferences = await _repository.GetAsync(householdId, personId, cancellationToken)
            ?? NotificationPreferences.CreateDefault(householdId, personId);

        return ToResponse(preferences);
    }

    /// <inheritdoc />
    public async Task<NotificationPreferencesResponse?> UpdateAsync(
        Guid householdId,
        Guid personId,
        IReadOnlyList<NotificationTypePreferenceDto> types,
        CancellationToken cancellationToken = default)
    {
        if (!IsValid(types))
            return null;

        var current = await _repository.GetAsync(householdId, personId, cancellationToken)
            ?? NotificationPreferences.CreateDefault(householdId, personId);

        var disabledTypes = new HashSet<NotificationType>(current.DisabledTypes);
        var futureScopeTypes = new HashSet<NotificationType>(current.FutureScopeTypes);

        foreach (var item in types)
        {
            if (item.Enabled)
                disabledTypes.Remove(item.Type);
            else
                disabledTypes.Add(item.Type);

            if (!IsNudgeType(item.Type))
            {
                if (item.DateScope == DateScope.TodayAndFuture)
                    futureScopeTypes.Add(item.Type);
                else
                    futureScopeTypes.Remove(item.Type);
            }
        }

        var updated = new NotificationPreferences(householdId, personId, disabledTypes, futureScopeTypes);
        await _repository.UpsertAsync(updated, cancellationToken);

        return ToResponse(updated);
    }

    private static bool IsNudgeType(NotificationType type) =>
        type is NotificationType.NudgeStandard or NotificationType.NudgeCustom;

    // RequestValidator does not validate the items of a list, so every item is checked here.
    private static bool IsValid(IReadOnlyList<NotificationTypePreferenceDto> types)
    {
        var seenTypes = new HashSet<NotificationType>();

        foreach (var item in types)
        {
            if (item is null || !Enum.IsDefined(item.Type) || !seenTypes.Add(item.Type))
                return false;

            if (IsNudgeType(item.Type))
            {
                if (item.DateScope is not null)
                    return false;
            }
            else if (item.DateScope is null || !Enum.IsDefined(item.DateScope.Value))
            {
                return false;
            }
        }

        return true;
    }

    private static NotificationPreferencesResponse ToResponse(NotificationPreferences preferences)
    {
        var types = Enum.GetValues<NotificationType>()
            .Select(x => new NotificationTypePreferenceDto(
                x,
                preferences.IsEnabled(x),
                IsNudgeType(x) ? null : preferences.GetDateScope(x)))
            .ToList();

        return new NotificationPreferencesResponse(types);
    }
}
