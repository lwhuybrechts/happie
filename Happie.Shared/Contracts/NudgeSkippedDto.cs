namespace Happie.Shared.Contracts;

/// <summary>Describes a recipient that was skipped by a nudge, with a reason code from <see cref="NudgeSkipReasons"/>.</summary>
public record NudgeSkippedDto(
    Guid RecipientHousemateId,
    string Reason
);
