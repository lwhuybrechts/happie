namespace Happie.Shared.Domain;

/// <summary>
/// The kind of push notification a housemate can switch on or off. Append-only: never reorder or remove members,
/// because the integer value is persisted in Table Storage.
/// </summary>
public enum NotificationType
{
    /// <summary>A nudge sent with a predefined message.</summary>
    NudgeStandard = 0,

    /// <summary>A nudge sent with a custom message.</summary>
    NudgeCustom = 1,

    /// <summary>An automatic notification about an attendance change.</summary>
    Attendance = 2,

    /// <summary>An automatic notification about a dish change.</summary>
    Dish = 3,

    /// <summary>An automatic notification about a dinner time change.</summary>
    DinnerTime = 4,

    /// <summary>An automatic notification about a comment change.</summary>
    Comment = 5,

    /// <summary>An automatic notification about a chef change.</summary>
    Chef = 6,

    /// <summary>An automatic notification about a guest change.</summary>
    Guests = 7,
}
