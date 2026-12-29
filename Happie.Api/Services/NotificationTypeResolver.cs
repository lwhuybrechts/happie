using Happie.Shared.Domain;

namespace Happie.Api.Services;

/// <summary>Maps a history translation key to the notification types it covers.</summary>
public static class NotificationTypeResolver
{
    private static readonly NotificationType[] AttendanceTypes = [NotificationType.Attendance];

    private static readonly NotificationType[] DishTypes = [NotificationType.Dish];

    private static readonly NotificationType[] DinnerTimeTypes = [NotificationType.DinnerTime];

    // The combined dish and dinner time notification covers both types.
    private static readonly NotificationType[] CombinedDishTypes = [NotificationType.Dish, NotificationType.DinnerTime];

    private static readonly NotificationType[] CommentTypes = [NotificationType.Comment];

    private static readonly NotificationType[] ChefTypes = [NotificationType.Chef];

    private static readonly NotificationType[] GuestTypes = [NotificationType.Guests];

    /// <summary>Returns the notification types for the translation key. Throws <see cref="InvalidOperationException"/> for an unmapped key.</summary>
    public static IReadOnlyList<NotificationType> Resolve(string translationKey) =>
        translationKey switch
        {
            TranslationKeys.HistoryAttendanceSet or TranslationKeys.HistoryAttendanceSetSelf => AttendanceTypes,
            // A cleared dinner time never triggers a notification, so HistoryDishSetDinnerTimeCleared maps to the dish only.
            TranslationKeys.HistoryDishSet or TranslationKeys.HistoryDishDeleted or TranslationKeys.HistoryDishSetDinnerTimeCleared => DishTypes,
            TranslationKeys.HistoryDinnerTimeSet or TranslationKeys.HistoryDinnerTimeCleared => DinnerTimeTypes,
            TranslationKeys.HistoryDishAndDinnerTimeSet => CombinedDishTypes,
            TranslationKeys.HistoryCommentSet
                or TranslationKeys.HistoryCommentSetSelf
                or TranslationKeys.HistoryCommentDeleted
                or TranslationKeys.HistoryCommentDeletedSelf => CommentTypes,
            TranslationKeys.HistoryChefStatusChanged or TranslationKeys.HistoryChefStatusChangedSelf => ChefTypes,
            TranslationKeys.HistoryGuestAdded
                or TranslationKeys.HistoryGuestAddedSelf
                or TranslationKeys.HistoryGuestRemoved
                or TranslationKeys.HistoryGuestRemovedSelf => GuestTypes,
            _ => throw new InvalidOperationException($"No notification type mapping for translation key: {translationKey}"),
        };
}
