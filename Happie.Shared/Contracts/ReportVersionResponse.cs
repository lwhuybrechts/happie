using System.Text.Json.Serialization;

namespace Happie.Shared.Contracts;

/// <summary>Response body of the report version endpoint.</summary>
public record ReportVersionResponse(
    [property: JsonPropertyName("previousVersion")]
    string? PreviousVersion);
