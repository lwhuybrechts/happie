namespace Happie.Shared.Domain;

/// <summary>The type of change recorded in a day history entry.</summary>
public enum ChangeType
{
    Attendance,
    Dish,
    Comment,
    ChefStatusChanged,
    DinnerTime,
    DishAndDinnerTime,
    GuestAdded,
    GuestRemoved,
    GuestChefStatus,
}
