namespace Happie.Web.Components;

/// <summary>The view that <see cref="SettingsModal"/> currently shows.</summary>
internal enum SettingsModalView
{
    /// <summary>Language, appearance and about sections.</summary>
    Settings,

    /// <summary>The list of all released versions.</summary>
    ReleaseNotes,

    /// <summary>The releases since the version the housemate used before.</summary>
    WhatsNew
}
