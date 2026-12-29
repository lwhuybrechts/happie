namespace Happie.Api.Services;

/// <summary>The outcome of sending one payload to every device of one person.</summary>
/// <param name="SucceededCount">The number of devices that accepted the message.</param>
/// <param name="FailedCount">The number of devices that rejected the message or could not be reached.</param>
/// <param name="FirstErrorMessage">The message of the first failure, or null when no device failed.</param>
public record PushDispatchResult(int SucceededCount, int FailedCount, string? FirstErrorMessage)
{
    /// <summary>Gets the number of devices that were attempted.</summary>
    public int AttemptedCount => SucceededCount + FailedCount;

    /// <summary>Gets a value indicating whether at least one device received the message.</summary>
    public bool AnySucceeded => SucceededCount > 0;

    /// <summary>Gets a value indicating whether at least one device was attempted and every attempt failed.</summary>
    public bool AllFailed => FailedCount > 0 && SucceededCount == 0;
}
