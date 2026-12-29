namespace Happie.Web.Services;

/// <summary>The push notification status of the current device for the active person.</summary>
public enum PushStatus
{
    // The browser does not support push notifications.
    Unsupported,

    // The user denied the notification permission in the browser.
    Denied,

    // Push is not active on this device: not yet asked, turned off, or not subscribed.
    NotEnabled,

    // This device has a push subscription and the person has not opted out.
    Enabled
}
