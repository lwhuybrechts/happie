using Happie.Api.Domain;
using Happie.Shared.Domain;

namespace Happie.Api.Handlers;

/// <summary>Selects the persons that take part in the statistics of a date range.</summary>
public static class StatisticsPersonFilter
{
    /// <summary>
    /// Returns the non-deleted housemates plus the non-deleted guests that have at least one attendance record
    /// within the inclusive date range.
    /// </summary>
    public static List<Housemate> GetVisiblePersons(
        IReadOnlyList<Housemate> persons,
        IReadOnlyList<AttendanceRecord> attendance,
        DateOnly from,
        DateOnly to)
    {
        var personIdsWithAttendance = attendance
            .Where(x => x.Date >= from && x.Date <= to)
            .Select(x => x.HousemateId)
            .ToHashSet();

        return persons
            .Where(x => !x.IsDeleted)
            .Where(x => x.Kind == PersonKind.Housemate || personIdsWithAttendance.Contains(x.Id))
            .ToList();
    }
}
