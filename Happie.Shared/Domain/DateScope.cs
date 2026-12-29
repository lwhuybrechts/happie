namespace Happie.Shared.Domain;

/// <summary>
/// The dates for which a housemate receives an automatic notification type. Append-only: never reorder or remove members,
/// because the integer value is persisted in Table Storage.
/// </summary>
public enum DateScope
{
    /// <summary>Only changes to today and tomorrow.</summary>
    TodayAndTomorrow = 0,

    /// <summary>Changes to today and every future date.</summary>
    TodayAndFuture = 1,
}
