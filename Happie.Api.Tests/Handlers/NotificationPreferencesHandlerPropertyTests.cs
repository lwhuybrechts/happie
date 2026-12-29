using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;
using Happie.Api.Domain;
using Happie.Api.Handlers;
using Happie.Api.Infrastructure.Repositories;
using Happie.Shared.Contracts;
using Happie.Shared.Domain;
using Moq;

namespace Happie.Api.Tests.Handlers;

/// <summary>
/// Property-based tests for <see cref="NotificationPreferencesHandler.UpdateAsync"/>.
/// Validates: Requirements 3.4, 4.3
/// </summary>
public class NotificationPreferencesHandlerPropertyTests
{
    private static readonly NotificationType[] AllTypes = Enum.GetValues<NotificationType>();

    private readonly Mock<INotificationPreferencesRepository> _repositoryMock = new();
    private readonly NotificationPreferencesHandler _sut;

    // The preferences the repository currently holds, updated by the upsert setup.
    private NotificationPreferences? _stored;

    /// <summary>Initializes a new instance of <see cref="NotificationPreferencesHandlerPropertyTests"/>.</summary>
    public NotificationPreferencesHandlerPropertyTests()
    {
        _sut = new NotificationPreferencesHandler(_repositoryMock.Object);
    }

    // Feature: push-notification-settings, Property 4: Preferences update merge
    /// <summary>
    /// The result has the updated values for the listed types and the previous values for all other types.
    /// Validates: Requirements 3.4
    /// </summary>
    [Property(MaxTest = 100)]
    public Property UpdateAsync_ValidUpdate_MergesListedTypesAndKeepsOthers()
    {
        return Prop.ForAll(
            ScenarioArb(),
            async scenario =>
            {
                // Arrange.
                SetupRepository(scenario.Stored);
                var previous = ToPreferences(scenario.Stored);

                // Act.
                var result = await _sut.UpdateAsync(scenario.Stored.HouseholdId, scenario.Stored.PersonId, scenario.Update);

                // Assert.
                var expected = AllTypes
                    .Select(x => scenario.Update.FirstOrDefault(y => y.Type == x) ?? previous[x])
                    .ToList();
                var actual = result?.Types ?? new List<NotificationTypePreferenceDto>();
                return (result is not null && expected.SequenceEqual(actual))
                    .Label($"Expected {string.Join(", ", expected)} but got {string.Join(", ", actual)}");
            });
    }

    // Feature: push-notification-settings, Property 4: Preferences update merge
    /// <summary>
    /// Applying the same update twice gives the same result as applying it once.
    /// Validates: Requirements 4.3
    /// </summary>
    [Property(MaxTest = 100)]
    public Property UpdateAsync_SameUpdateTwice_EqualsApplyingOnce()
    {
        return Prop.ForAll(
            ScenarioArb(),
            async scenario =>
            {
                // Arrange.
                SetupRepository(scenario.Stored);

                // Act.
                var once = await _sut.UpdateAsync(scenario.Stored.HouseholdId, scenario.Stored.PersonId, scenario.Update);
                var twice = await _sut.UpdateAsync(scenario.Stored.HouseholdId, scenario.Stored.PersonId, scenario.Update);

                // Assert.
                return (once is not null && twice is not null && once.Types.SequenceEqual(twice.Types))
                    .Label("Expected the second application to leave the result unchanged");
            });
    }

    private void SetupRepository(NotificationPreferences stored)
    {
        _stored = stored;
        _repositoryMock.Reset();
        _repositoryMock
            .Setup(x => x.GetAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => _stored);
        _repositoryMock
            .Setup(x => x.UpsertAsync(It.IsAny<NotificationPreferences>(), It.IsAny<CancellationToken>()))
            .Callback<NotificationPreferences, CancellationToken>((preferences, _) => _stored = preferences)
            .Returns(Task.CompletedTask);
    }

    private static Dictionary<NotificationType, NotificationTypePreferenceDto> ToPreferences(NotificationPreferences stored) =>
        AllTypes.ToDictionary(
            x => x,
            x => new NotificationTypePreferenceDto(x, stored.IsEnabled(x), IsNudgeType(x) ? null : stored.GetDateScope(x)));

    private static bool IsNudgeType(NotificationType type) =>
        type is NotificationType.NudgeStandard or NotificationType.NudgeCustom;

    private static Arbitrary<NotificationPreferencesUpdateScenario> ScenarioArb()
    {
        var flagsGen = Gen.Elements(true, false).ArrayOf(AllTypes.Length);
        var gen = ArbMap.Default.GeneratorFor<Guid>().SelectMany(householdId =>
            ArbMap.Default.GeneratorFor<Guid>().SelectMany(personId =>
                flagsGen.SelectMany(disabledFlags =>
                    flagsGen.SelectMany(futureFlags =>
                        flagsGen.SelectMany(listedFlags =>
                            flagsGen.SelectMany(enabledFlags =>
                                flagsGen.Select(updateFutureFlags =>
                                    CreateScenario(
                                        householdId,
                                        personId,
                                        disabledFlags,
                                        futureFlags,
                                        listedFlags,
                                        enabledFlags,
                                        updateFutureFlags))))))));
        return Arb.From(gen);
    }

    private static NotificationPreferencesUpdateScenario CreateScenario(
        Guid householdId,
        Guid personId,
        bool[] disabledFlags,
        bool[] futureFlags,
        bool[] listedFlags,
        bool[] enabledFlags,
        bool[] updateFutureFlags)
    {
        var disabledTypes = AllTypes.Where(x => disabledFlags[(int)x]).ToHashSet();
        var futureTypes = AllTypes.Where(x => !IsNudgeType(x) && futureFlags[(int)x]).ToHashSet();
        var update = AllTypes
            .Where(x => listedFlags[(int)x])
            .Select(x => new NotificationTypePreferenceDto(
                x,
                enabledFlags[(int)x],
                IsNudgeType(x)
                    ? null
                    : updateFutureFlags[(int)x] ? DateScope.TodayAndFuture : DateScope.TodayAndTomorrow))
            .ToList();
        return new NotificationPreferencesUpdateScenario(
            new NotificationPreferences(householdId, personId, disabledTypes, futureTypes),
            update);
    }
}
