using Happie.Shared.Domain;

namespace Happie.Api.Domain;

/// <summary>The attendance status of a housemate for a specific day.</summary>
public record AttendanceRecord(
    Guid HouseholdId,
    Guid HousemateId,
    DateOnly Date,
    AttendanceStatus Status,
    bool IsChef,
    DateTimeOffset? LastModified
)
{
    /// <summary>
    /// Whether a guest with this record attends the day. A guest attends while eating in or unsure.
    /// A guest that leaves the day loses the record, so no other status counts as attending.
    /// </summary>
    public bool IsGuestAttending => Status is AttendanceStatus.EatingIn or AttendanceStatus.Unknown;
}
