namespace Happie.Api.Constants;

/// <summary>Keys used to store validated identity values in <see cref="Microsoft.Azure.Functions.Worker.FunctionContext.Items"/>.</summary>
public static class FunctionContextKeys
{
    /// <summary>Key for the validated household ID (Guid).</summary>
    public const string HouseholdId = "HouseholdId";

    /// <summary>Key for the validated housemate ID (Guid).</summary>
    public const string HousemateId = "HousemateId";

    /// <summary>Key for the pinned person ID of a guest session (Guid).</summary>
    public const string PersonId = "PersonId";

    /// <summary>Key for the session role, e.g. "guest" (string).</summary>
    public const string Role = "Role";
}
