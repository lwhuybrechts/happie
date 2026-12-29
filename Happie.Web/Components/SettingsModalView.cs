namespace Happie.Web.Components;

/// <summary>The view that <see cref="SettingsModal"/> currently shows.</summary>
internal enum SettingsModalView
{
    /// <summary>Language, appearance and about sections.</summary>
    Settings,

    /// <summary>The list of all released versions.</summary>
    ReleaseNotes,

    /// <summary>The releases since the version the housemate used before.</summary>
    WhatsNew,

    /// <summary>The menu with the entries for this device and the notification types.</summary>
    PushSettings,

    /// <summary>The push status, enable and turn off actions of this device.</summary>
    PushDevice,

    /// <summary>The notification types of the housemate with their toggles and date scopes.</summary>
    PushTypes
}
