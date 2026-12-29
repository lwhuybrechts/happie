using Happie.Shared.Domain;

namespace Happie.Api.Domain;

/// <summary>
/// The push notification preferences of one person. Only deviations from the default are stored, so a person without a record
/// and a Notification_Type added later are both enabled with the <see cref="DateScope.TodayAndTomorrow"/> scope.
/// </summary>
public record NotificationPreferences(
    Guid HouseholdId,
    Guid PersonId,
    // The types the person switched off.
    IReadOnlySet<NotificationType> DisabledTypes,
    // The automatic types that use the TodayAndFuture scope.
    IReadOnlySet<NotificationType> FutureScopeTypes)
{
    /// <summary>Returns the preferences of a person without a stored record: every type enabled with the default scope.</summary>
    public static NotificationPreferences CreateDefault(Guid householdId, Guid personId) =>
        new(householdId, personId, new HashSet<NotificationType>(), new HashSet<NotificationType>());

    /// <summary>Returns true when the person receives notifications of the given type.</summary>
    public bool IsEnabled(NotificationType type) => !DisabledTypes.Contains(type);

    /// <summary>Returns the date scope of the given type, which is <see cref="DateScope.TodayAndTomorrow"/> unless the type is in the future-scope set.</summary>
    public DateScope GetDateScope(NotificationType type) =>
        FutureScopeTypes.Contains(type) ? DateScope.TodayAndFuture : DateScope.TodayAndTomorrow;

    /// <summary>Compares the identity and the contents of both sets, so equal preferences are equal regardless of the set instances.</summary>
    public virtual bool Equals(NotificationPreferences? other) =>
        other is not null
        && HouseholdId == other.HouseholdId
        && PersonId == other.PersonId
        && DisabledTypes.SetEquals(other.DisabledTypes)
        && FutureScopeTypes.SetEquals(other.FutureScopeTypes);

    /// <summary>Returns a hash code that does not depend on the order of the set members.</summary>
    public override int GetHashCode()
    {
        var disabledHash = DisabledTypes.Aggregate(0, (hash, x) => hash ^ ((int)x + 1) * 31);
        var futureHash = FutureScopeTypes.Aggregate(0, (hash, x) => hash ^ ((int)x + 1) * 17);
        return HashCode.Combine(HouseholdId, PersonId, disabledHash, futureHash);
    }
}
