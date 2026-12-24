namespace Happie.E2ETests.Infrastructure;

/// <summary>The login state that is placed in the browser's local storage so a test starts logged in.</summary>
public record E2ESession(string Jwt, string HouseholdId, string HousemateId, string HousemateName, string HousemateColor);
