using System.Text.Json.Serialization;

namespace Happie.Shared.Contracts;

/// <summary>
/// The full day plan for a specific date, as returned by GET /api/days/{date}.
/// <paramref name="Attendance"/> lists the active housemates. <paramref name="GuestAttendance"/> lists the active guests
/// that attend on this date, and is null only when the response was cached before guests existed.
/// </summary>
public record DayPlanResponse(
    [property: JsonPropertyName("date")] DateOnly Date,
    [property: JsonPropertyName("dish")] DishDto? Dish,
    [property: JsonPropertyName("attendance")] IReadOnlyList<AttendanceDto> Attendance,
    [property: JsonPropertyName("comments")] IReadOnlyList<CommentDto> Comments,
    [property: JsonPropertyName("history")] IReadOnlyList<HistoryEntryDto> History,
    [property: JsonPropertyName("guestAttendance")] IReadOnlyList<AttendanceDto>? GuestAttendance = null);
