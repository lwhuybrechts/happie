using System.Text.Json.Serialization;

namespace Happie.Shared.Contracts;

/// <summary>Response body for a successful login.</summary>
/// <remarks>
/// For household sessions the role is "housemate", the guest profile is null, and the housemate list contains
/// the active housemates of the household. For guest sessions the role is "guest", the guest profile describes
/// the logged-in guest, and the housemate list is empty because guests never select an active housemate.
/// </remarks>
public record LoginResponse(
    [property: JsonPropertyName("token")] string Token,
    [property: JsonPropertyName("housemates")] IReadOnlyList<HousemateDto> Housemates,
    [property: JsonPropertyName("role")] string Role = "housemate",
    [property: JsonPropertyName("guest")] GuestDto? Guest = null);
