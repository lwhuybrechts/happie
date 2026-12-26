namespace Happie.E2ETests.Screenshots;

/// <summary>One state that every screenshot set captures. The file name is {Id}-{phone|desktop}.png.</summary>
/// <param name="Id">The page or modal and the state, for example day-plan-chef-active.</param>
/// <param name="Page">The page or modal that shows the state, as named in the project context.</param>
/// <param name="Description">What the state shows and how the capture reaches it.</param>
/// <param name="Optional">Whether the state may be missing from the app, like the Settings modal before it exists.</param>
/// <param name="LoggedIn">Whether the capture starts logged in. The login states start logged out.</param>
public sealed record ScreenshotManifestEntry(string Id, string Page, string Description, bool Optional = false, bool LoggedIn = true);
