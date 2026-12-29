namespace Happie.Shared.Contracts;

/// <summary>Response body for a nudge request, containing per-recipient delivery failures and skipped recipients.</summary>
public record NudgeResponse(
    IReadOnlyList<NudgeFailureDto> Failures,
    IReadOnlyList<NudgeSkippedDto>? Skipped = null
)
{
    /// <summary>The recipients that were skipped. Empty when nobody was skipped.</summary>
    public IReadOnlyList<NudgeSkippedDto> Skipped { get; init; } = Skipped ?? [];
}
