using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using Happie.Shared.Domain;

namespace Happie.Shared.Contracts;

/// <summary>
/// Request body for updating the attendance status of a guest that attends a given day.
/// A guest is either eating in or unsure. Leaving the day is a separate delete request.
/// </summary>
public record UpdateGuestStatusRequest(
    [property: JsonPropertyName("status")]
    [property: AllowedValues(AttendanceStatus.EatingIn, AttendanceStatus.Unknown, ErrorMessage = "A guest status must be EatingIn or Unknown.")]
    AttendanceStatus Status);
