using ExpectedObjects;
using Happie.Api.Domain;
using Happie.Api.Handlers;
using Happie.Api.Infrastructure.Repositories;
using Happie.Shared.Contracts;
using Happie.Shared.Domain;
using Moq;

namespace Happie.Api.Tests.Handlers;

/// <summary>Unit tests for <see cref="NotificationPreferencesHandler"/>.</summary>
public class NotificationPreferencesHandlerTests
{
    private readonly Guid _householdId = Guid.NewGuid();
    private readonly Guid _personId = Guid.NewGuid();
    private readonly Mock<INotificationPreferencesRepository> _repositoryMock = new();
    private readonly NotificationPreferencesHandler _sut;

    /// <summary>Initializes a new instance of <see cref="NotificationPreferencesHandlerTests"/>.</summary>
    public NotificationPreferencesHandlerTests()
    {
        _sut = new NotificationPreferencesHandler(_repositoryMock.Object);
    }

    /// <summary>A person without a stored record gets every type enabled with the default scope.</summary>
    [Fact]
    public async Task GetAsync_NoStoredRecord_ReturnsDefaults()
    {
        // Arrange.
        SetupGet(null);

        // Act.
        var result = await _sut.GetAsync(_householdId, _personId);

        // Assert.
        CreateResponse().Types.ToExpectedObject().ShouldEqual(result.Types);
    }

    /// <summary>A stored record is reflected in the response, with one entry per type.</summary>
    [Fact]
    public async Task GetAsync_StoredRecord_ReturnsStoredValues()
    {
        // Arrange.
        SetupGet(CreatePreferences(
            [NotificationType.NudgeCustom, NotificationType.Dish],
            [NotificationType.Attendance]));

        // Act.
        var result = await _sut.GetAsync(_householdId, _personId);

        // Assert.
        var expected = CreateResponse(
            disabledTypes: [NotificationType.NudgeCustom, NotificationType.Dish],
            futureTypes: [NotificationType.Attendance]);
        expected.Types.ToExpectedObject().ShouldEqual(result!.Types);
    }

    /// <summary>An invalid update is rejected.</summary>
    [Theory]
    [MemberData(nameof(InvalidUpdates))]
    public async Task UpdateAsync_InvalidTypes_ReturnsNull(List<NotificationTypePreferenceDto> types)
    {
        // Arrange.
        // Act.
        var result = await _sut.UpdateAsync(_householdId, _personId, types);

        // Assert.
        Assert.Null(result);
    }

    /// <summary>An invalid update stores nothing.</summary>
    [Theory]
    [MemberData(nameof(InvalidUpdates))]
    public async Task UpdateAsync_InvalidTypes_StoresNothing(List<NotificationTypePreferenceDto> types)
    {
        // Arrange.
        // Act.
        await _sut.UpdateAsync(_householdId, _personId, types);

        // Assert.
        VerifyNothingStored();
    }

    /// <summary>The listed types change and the types that are not listed keep their stored values.</summary>
    [Fact]
    public async Task UpdateAsync_PartialUpdate_MergesWithStoredValues()
    {
        // Arrange.
        SetupGet(CreatePreferences(
            [NotificationType.NudgeCustom, NotificationType.Dish],
            [NotificationType.Attendance]));
        var types = new List<NotificationTypePreferenceDto>
        {
            new(NotificationType.Dish, true, DateScope.TodayAndTomorrow),
            new(NotificationType.Comment, false, DateScope.TodayAndFuture),
        };

        // Act.
        var result = await _sut.UpdateAsync(_householdId, _personId, types);

        // Assert.
        var expected = CreateResponse(
            disabledTypes: [NotificationType.NudgeCustom, NotificationType.Comment],
            futureTypes: [NotificationType.Attendance, NotificationType.Comment]);
        expected.Types.ToExpectedObject().ShouldEqual(result!.Types);
    }

    /// <summary>The merged preferences are stored for the given household and person.</summary>
    [Fact]
    public async Task UpdateAsync_ValidUpdate_UpsertsMergedPreferences()
    {
        // Arrange.
        SetupGet(null);
        var types = new List<NotificationTypePreferenceDto>
        {
            new(NotificationType.NudgeStandard, false),
            new(NotificationType.Guests, true, DateScope.TodayAndFuture),
        };

        // Act.
        await _sut.UpdateAsync(_householdId, _personId, types);

        // Assert.
        var expected = CreatePreferences([NotificationType.NudgeStandard], [NotificationType.Guests]);
        _repositoryMock.Verify(x => x.UpsertAsync(expected, It.IsAny<CancellationToken>()), Times.Once);
    }

    /// <summary>An empty list is valid and leaves the stored values unchanged.</summary>
    [Fact]
    public async Task UpdateAsync_EmptyList_ReturnsStoredValues()
    {
        // Arrange.
        SetupGet(CreatePreferences([NotificationType.Chef], []));

        // Act.
        var result = await _sut.UpdateAsync(_householdId, _personId, []);

        // Assert.
        CreateResponse(disabledTypes: [NotificationType.Chef]).Types.ToExpectedObject().ShouldEqual(result!.Types);
    }

    public static TheoryData<List<NotificationTypePreferenceDto>> InvalidUpdates() =>
        new()
        {
            // The same type listed twice.
            new List<NotificationTypePreferenceDto>
            {
                new(NotificationType.Attendance, true, DateScope.TodayAndTomorrow),
                new(NotificationType.Attendance, false, DateScope.TodayAndFuture),
            },
            // A nudge type with a date scope.
            new List<NotificationTypePreferenceDto> { new(NotificationType.NudgeStandard, true, DateScope.TodayAndTomorrow) },
            // An automatic type without a date scope.
            new List<NotificationTypePreferenceDto> { new(NotificationType.Comment, true) },
            // A notification type that is not defined in the enum.
            new List<NotificationTypePreferenceDto> { new((NotificationType)999, true) },
            // A date scope that is not defined in the enum.
            new List<NotificationTypePreferenceDto> { new(NotificationType.Chef, true, (DateScope)999) },
        };

    private void SetupGet(NotificationPreferences? returns)
    {
        _repositoryMock
            .Setup(x => x.GetAsync(_householdId, _personId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(returns);
    }

    private void VerifyNothingStored()
    {
        _repositoryMock.Verify(
            x => x.UpsertAsync(It.IsAny<NotificationPreferences>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    private NotificationPreferences CreatePreferences(
        NotificationType[] disabledTypes,
        NotificationType[] futureTypes) =>
        new(_householdId, _personId, disabledTypes.ToHashSet(), futureTypes.ToHashSet());

    private static NotificationPreferencesResponse CreateResponse(
        NotificationType[]? disabledTypes = null,
        NotificationType[]? futureTypes = null) =>
        new(Enum.GetValues<NotificationType>()
            .Select(x => new NotificationTypePreferenceDto(
                x,
                !(disabledTypes?.Contains(x) ?? false),
                x is NotificationType.NudgeStandard or NotificationType.NudgeCustom
                    ? null
                    : futureTypes?.Contains(x) ?? false ? DateScope.TodayAndFuture : DateScope.TodayAndTomorrow))
            .ToList());
}
