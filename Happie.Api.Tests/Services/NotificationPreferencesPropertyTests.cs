using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;
using Happie.Api.Domain;
using Happie.Shared.Domain;

namespace Happie.Api.Tests.Services;

/// <summary>Property-based tests for <see cref="NotificationPreferences"/>.</summary>
public class NotificationPreferencesPropertyTests
{
    private static readonly NotificationType[] _allTypes = Enum.GetValues<NotificationType>();

    /// <summary>
    /// For any set of disabled types and set of future-scope types, a type is enabled exactly when it is not disabled,
    /// and its date scope is TodayAndFuture exactly when it is in the future-scope set.
    /// **Validates: Requirements 3.2, 3.7, 4.2**
    /// </summary>
    // Feature: push-notification-settings, Property 2: Preference defaults
    [Property(MaxTest = 100)]
    public Property IsEnabledAndGetDateScope_AnyStoredSets_FollowTheSets()
    {
        return Prop.ForAll(
            ScenarioArb(),
            scenario =>
            {
                // Arrange.
                var sut = new NotificationPreferences(Guid.NewGuid(), Guid.NewGuid(), scenario.Disabled, scenario.Future);

                // Act.
                var mismatches = _allTypes
                    .Where(x => sut.IsEnabled(x) != !scenario.Disabled.Contains(x)
                        || sut.GetDateScope(x) != (scenario.Future.Contains(x) ? DateScope.TodayAndFuture : DateScope.TodayAndTomorrow))
                    .ToList();

                // Assert.
                return (mismatches.Count == 0)
                    .Label($"Disabled=[{string.Join(",", scenario.Disabled)}], future=[{string.Join(",", scenario.Future)}], mismatches=[{string.Join(",", mismatches)}]");
            });
    }

    /// <summary>
    /// For any household and person, the default preferences enable every type with the TodayAndTomorrow scope.
    /// **Validates: Requirements 3.2, 3.7, 4.2**
    /// </summary>
    // Feature: push-notification-settings, Property 2: Preference defaults
    [Property(MaxTest = 100)]
    public Property CreateDefault_AnyPerson_EnablesEveryTypeWithDefaultScope(Guid householdId, Guid personId)
    {
        // Arrange.
        // Act.
        var sut = NotificationPreferences.CreateDefault(householdId, personId);

        // Assert.
        var allDefault = _allTypes.All(x => sut.IsEnabled(x) && sut.GetDateScope(x) == DateScope.TodayAndTomorrow);

        return allDefault.Label($"HouseholdId={householdId}, personId={personId}");
    }

    private static Arbitrary<PreferenceSets> ScenarioArb()
    {
        var subsetGen = Gen.Elements(true, false)
            .ArrayOf(_allTypes.Length)
            .Select(flags => (IReadOnlySet<NotificationType>)_allTypes.Where((_, index) => flags[index]).ToHashSet());

        var gen = subsetGen.SelectMany(disabled => subsetGen.Select(future => new PreferenceSets(disabled, future)));

        return Arb.From(gen);
    }

    private sealed record PreferenceSets(IReadOnlySet<NotificationType> Disabled, IReadOnlySet<NotificationType> Future);
}
