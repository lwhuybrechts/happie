using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;
using Happie.Api.Domain;
using Happie.Api.Infrastructure.Entities;
using Happie.Api.Infrastructure.Mappers;
using Happie.Shared.Domain;

namespace Happie.Api.Tests.Infrastructure;

/// <summary>Property-based tests for <see cref="NotificationPreferencesMapper"/>.</summary>
public class NotificationPreferencesMapperPropertyTests
{
    private static readonly NotificationType[] _allTypes = Enum.GetValues<NotificationType>();

    private readonly NotificationPreferencesMapper _sut = new();

    /// <summary>
    /// For any valid preferences, mapping to an entity and back returns an equal value.
    /// **Validates: Requirements 3.6**
    /// </summary>
    // Feature: push-notification-settings, Property 3: Preferences storage round trip
    [Property(MaxTest = 100)]
    public Property ToModel_AfterToEntity_ReturnsEqualPreferences()
    {
        return Prop.ForAll(
            PreferencesArb(),
            preferences =>
            {
                // Arrange.
                // Act.
                var entity = _sut.ToEntity(preferences);
                var result = _sut.ToModel(preferences.HouseholdId, entity);

                // Assert.
                return (preferences == result)
                    .Label($"Disabled='{entity.DisabledTypes}', future='{entity.FutureScopeTypes}'");
            });
    }

    /// <summary>
    /// For any preferences and any unknown type numbers added to the entity, the unknown numbers are ignored.
    /// **Validates: Requirements 3.6**
    /// </summary>
    // Feature: push-notification-settings, Property 3: Preferences storage round trip
    [Property(MaxTest = 100)]
    public Property ToModel_EntityWithUnknownTypeNumbers_IgnoresThem()
    {
        return Prop.ForAll(
            PreferencesArb(),
            UnknownNumbersArb(),
            (preferences, unknownNumbers) =>
            {
                // Arrange.
                var entity = _sut.ToEntity(preferences);
                entity.DisabledTypes = string.Join(',', new[] { entity.DisabledTypes }.Concat(unknownNumbers).Where(x => x.Length > 0));
                entity.FutureScopeTypes = string.Join(',', unknownNumbers.Concat(new[] { entity.FutureScopeTypes }).Where(x => x.Length > 0));

                // Act.
                var result = _sut.ToModel(preferences.HouseholdId, entity);

                // Assert.
                return (preferences == result)
                    .Label($"Disabled='{entity.DisabledTypes}', future='{entity.FutureScopeTypes}'");
            });
    }

    private static Arbitrary<NotificationPreferences> PreferencesArb()
    {
        var subsetGen = Gen.Elements(true, false)
            .ArrayOf(_allTypes.Length)
            .Select(flags => (IReadOnlySet<NotificationType>)_allTypes.Where((_, index) => flags[index]).ToHashSet());

        var gen = subsetGen.SelectMany(disabled => subsetGen.Select(future =>
            new NotificationPreferences(Guid.NewGuid(), Guid.NewGuid(), disabled, future)));

        return Arb.From(gen);
    }

    private static Arbitrary<string[]> UnknownNumbersArb()
    {
        var known = _allTypes.Select(x => (int)x).ToHashSet();
        var gen = Gen.Choose(0, 1000)
            .Where(x => !known.Contains(x))
            .Select(x => x.ToString())
            .ArrayOf();

        return Arb.From(gen);
    }
}
