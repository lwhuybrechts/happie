using System.ComponentModel.DataAnnotations;

namespace Happie.Shared.Contracts;

/// <summary>Request body for removing the Web Push subscription of the active housemate when the session ends.</summary>
public record PushUnsubscribeRequest(
    [property: Required(ErrorMessage = "Endpoint is required.")]
    string Endpoint);
