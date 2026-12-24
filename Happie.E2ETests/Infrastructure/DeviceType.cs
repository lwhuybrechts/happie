namespace Happie.E2ETests.Infrastructure;

/// <summary>The kinds of device a test page emulates. The app switches between its mobile and desktop layout at 641 pixels.</summary>
public enum DeviceType
{
    // A touch phone of 390 by 844 pixels, using the mobile header and bottom navigation.
    Phone,

    // A mouse-driven desktop of 1280 by 800 pixels, using the sidebar layout.
    Desktop,
}
