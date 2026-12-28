namespace Happie.Api.Results;

/// <summary>Result returned by a report version operation.</summary>
public record ReportVersionResult(
    ReportVersionOutcome Outcome,
    string? PreviousVersion = null
);
