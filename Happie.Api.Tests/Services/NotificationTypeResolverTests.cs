using ExpectedObjects;
using Happie.Api.Services;
using Happie.Shared.Domain;

namespace Happie.Api.Tests.Services;

/// <summary>Unit tests for <see cref="NotificationTypeResolver"/>.</summary>
public class NotificationTypeResolverTests
{
    /// <summary>Every history key that maps to a single notification type returns exactly that type.</summary>
    [Theory]
    [InlineData(TranslationKeys.HistoryAttendanceSet, NotificationType.Attendance)]
    [InlineData(TranslationKeys.HistoryAttendanceSetSelf, NotificationType.Attendance)]
    [InlineData(TranslationKeys.HistoryDishSet, NotificationType.Dish)]
    [InlineData(TranslationKeys.HistoryDishDeleted, NotificationType.Dish)]
    [InlineData(TranslationKeys.HistoryDishSetDinnerTimeCleared, NotificationType.Dish)]
    [InlineData(TranslationKeys.HistoryDinnerTimeSet, NotificationType.DinnerTime)]
    [InlineData(TranslationKeys.HistoryDinnerTimeCleared, NotificationType.DinnerTime)]
    [InlineData(TranslationKeys.HistoryCommentSet, NotificationType.Comment)]
    [InlineData(TranslationKeys.HistoryCommentSetSelf, NotificationType.Comment)]
    [InlineData(TranslationKeys.HistoryCommentDeleted, NotificationType.Comment)]
    [InlineData(TranslationKeys.HistoryCommentDeletedSelf, NotificationType.Comment)]
    [InlineData(TranslationKeys.HistoryChefStatusChanged, NotificationType.Chef)]
    [InlineData(TranslationKeys.HistoryChefStatusChangedSelf, NotificationType.Chef)]
    [InlineData(TranslationKeys.HistoryGuestAdded, NotificationType.Guests)]
    [InlineData(TranslationKeys.HistoryGuestAddedSelf, NotificationType.Guests)]
    [InlineData(TranslationKeys.HistoryGuestRemoved, NotificationType.Guests)]
    [InlineData(TranslationKeys.HistoryGuestRemovedSelf, NotificationType.Guests)]
    public void Resolve_SingleTypeKey_ReturnsThatType(string translationKey, NotificationType expectedType)
    {
        // Arrange.
        var expected = new[] { expectedType };

        // Act.
        var result = NotificationTypeResolver.Resolve(translationKey);

        // Assert.
        expected.ToExpectedObject().ShouldEqual(result);
    }

    /// <summary>The combined dish and dinner time key covers both types.</summary>
    [Fact]
    public void Resolve_CombinedDishAndDinnerTimeKey_ReturnsDishAndDinnerTime()
    {
        // Arrange.
        var expected = new[] { NotificationType.Dish, NotificationType.DinnerTime };

        // Act.
        var result = NotificationTypeResolver.Resolve(TranslationKeys.HistoryDishAndDinnerTimeSet);

        // Assert.
        expected.ToExpectedObject().ShouldEqual(result);
    }

    /// <summary>A key without a mapping throws an <see cref="InvalidOperationException"/>.</summary>
    [Fact]
    public void Resolve_UnknownKey_ThrowsInvalidOperationException()
    {
        // Arrange.
        const string translationKey = "HistoryUnknownKey";

        // Act.
        var act = () => NotificationTypeResolver.Resolve(translationKey);

        // Assert.
        Assert.Throws<InvalidOperationException>(act);
    }
}
