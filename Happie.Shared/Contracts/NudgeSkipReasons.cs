namespace Happie.Shared.Contracts;

/// <summary>Reason codes for a recipient that a nudge skipped.</summary>
public static class NudgeSkipReasons
{
    /// <summary>The recipient has no push subscription.</summary>
    public const string PushNotEnabled = "PUSH_NOT_ENABLED";

    /// <summary>The recipient turned off the notification type of the nudge.</summary>
    public const string TypeDisabled = "TYPE_DISABLED";
}
