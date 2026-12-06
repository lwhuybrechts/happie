using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace Happie.Shared.Contracts;

/// <summary>Request body for adding a guest to a day plan.</summary>
public record AddDayGuestRequest(
    [property: JsonPropertyName("guestId")]
    [property: Required(ErrorMessage = "Guest ID is required.")]
    Guid? GuestId);
