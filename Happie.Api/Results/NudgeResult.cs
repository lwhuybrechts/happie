using Happie.Shared.Contracts;

namespace Happie.Api.Results;

/// <summary>The result of a nudge operation, containing per-recipient delivery failures and skipped recipients.</summary>
public record NudgeResult(
    IReadOnlyList<NudgeFailureDto> Failures,
    IReadOnlyList<NudgeSkippedDto>? Skipped = null
)
{
    /// <summary>The recipients that were skipped. Empty when nobody was skipped.</summary>
    public IReadOnlyList<NudgeSkippedDto> Skipped { get; init; } = Skipped ?? [];
}
