using System.Security.Claims;
using ExpectedObjects;
using Happie.Api.Authorization;

namespace Happie.Api.Tests.Authorization;

/// <summary>Unit tests for <see cref="SessionClaims"/>.</summary>
public class SessionClaimsTests
{
    /// <summary>The householdId claim is resolved into a GUID.</summary>
    [Fact]
    public void TryResolveHousehold_ValidClaim_ReturnsTrueAndHouseholdId()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var principal = CreatePrincipal(householdId, null, null);

        // Act.
        var resolved = SessionClaims.TryResolveHousehold(principal, out var extractedHouseholdId);

        // Assert.
        new { Resolved = true, HouseholdId = householdId }
            .ToExpectedObject()
            .ShouldEqual(new { Resolved = resolved, HouseholdId = extractedHouseholdId });
    }

    /// <summary>A principal without a householdId claim is rejected.</summary>
    [Fact]
    public void TryResolveHousehold_MissingClaim_ReturnsFalse()
    {
        // Arrange.
        var principal = CreatePrincipal(null, null, null);

        // Act.
        var resolved = SessionClaims.TryResolveHousehold(principal, out _);

        // Assert.
        Assert.False(resolved);
    }

    /// <summary>A non-GUID householdId claim is rejected.</summary>
    [Fact]
    public void TryResolveHousehold_NonGuidClaim_ReturnsFalse()
    {
        // Arrange.
        var identity = new ClaimsIdentity(new[] { new Claim("householdId", "not-a-guid") }, "Test");
        var principal = new ClaimsPrincipal(identity);

        // Act.
        var resolved = SessionClaims.TryResolveHousehold(principal, out _);

        // Assert.
        Assert.False(resolved);
    }

    /// <summary>A housemate principal resolves the acting person from the X-Housemate-Id header.</summary>
    [Fact]
    public void TryResolveActingPerson_HousemateWithHeader_ReturnsTrueAndHeaderPersonId()
    {
        // Arrange.
        var housemateId = Guid.NewGuid();
        var principal = CreatePrincipal(Guid.NewGuid(), null, null);

        // Act.
        var resolved = SessionClaims.TryResolveActingPerson(principal, housemateId.ToString(), out var actingPersonId, out var headerMismatch);

        // Assert.
        new { Resolved = true, ActingPersonId = housemateId, HeaderMismatch = false }
            .ToExpectedObject()
            .ShouldEqual(new { Resolved = resolved, ActingPersonId = actingPersonId, HeaderMismatch = headerMismatch });
    }

    /// <summary>A housemate principal without a valid header is rejected.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not-a-guid")]
    public void TryResolveActingPerson_HousemateWithInvalidHeader_ReturnsFalse(string? header)
    {
        // Arrange.
        var principal = CreatePrincipal(Guid.NewGuid(), null, null);

        // Act.
        var resolved = SessionClaims.TryResolveActingPerson(principal, header, out _, out _);

        // Assert.
        Assert.False(resolved);
    }

    /// <summary>A pinned principal resolves the acting person from the personId claim, header optional.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void TryResolveActingPerson_PinnedPrincipalWithoutHeader_ReturnsPinnedPersonId(string? header)
    {
        // Arrange.
        var pinnedPersonId = Guid.NewGuid();
        var principal = CreatePrincipal(Guid.NewGuid(), pinnedPersonId, "guest");

        // Act.
        var resolved = SessionClaims.TryResolveActingPerson(principal, header, out var actingPersonId, out var headerMismatch);

        // Assert.
        new { Resolved = true, ActingPersonId = pinnedPersonId, HeaderMismatch = false }
            .ToExpectedObject()
            .ShouldEqual(new { Resolved = resolved, ActingPersonId = actingPersonId, HeaderMismatch = headerMismatch });
    }

    /// <summary>A pinned principal with a matching header resolves the pinned person.</summary>
    [Fact]
    public void TryResolveActingPerson_PinnedPrincipalWithMatchingHeader_ReturnsPinnedPersonId()
    {
        // Arrange.
        var pinnedPersonId = Guid.NewGuid();
        var principal = CreatePrincipal(Guid.NewGuid(), pinnedPersonId, "guest");

        // Act.
        var resolved = SessionClaims.TryResolveActingPerson(principal, pinnedPersonId.ToString(), out var actingPersonId, out var headerMismatch);

        // Assert.
        Assert.True(resolved);
        Assert.Equal(pinnedPersonId, actingPersonId);
        Assert.False(headerMismatch);
    }

    /// <summary>A pinned principal with a different header value is rejected as a mismatch.</summary>
    [Fact]
    public void TryResolveActingPerson_PinnedPrincipalWithDifferentHeader_ReturnsFalseWithMismatch()
    {
        // Arrange.
        var pinnedPersonId = Guid.NewGuid();
        var principal = CreatePrincipal(Guid.NewGuid(), pinnedPersonId, "guest");

        // Act.
        var resolved = SessionClaims.TryResolveActingPerson(principal, Guid.NewGuid().ToString(), out _, out var headerMismatch);

        // Assert.
        Assert.False(resolved);
        Assert.True(headerMismatch);
    }

    /// <summary>Only the exact guest role value marks a principal as guest.</summary>
    [Theory]
    [InlineData("guest", true)]
    [InlineData("housemate", false)]
    [InlineData(null, false)]
    public void IsGuest_RoleClaim_DetectsGuestSessions(string? role, bool expected)
    {
        // Arrange.
        var principal = CreatePrincipal(Guid.NewGuid(), null, role);

        // Act.
        var isGuest = SessionClaims.IsGuest(principal);

        // Assert.
        Assert.Equal(expected, isGuest);
    }

    private static ClaimsPrincipal CreatePrincipal(Guid? householdId, Guid? personId, string? role)
    {
        var claims = new List<Claim>();

        if (householdId.HasValue)
            claims.Add(new Claim("householdId", householdId.Value.ToString()));

        if (personId.HasValue)
            claims.Add(new Claim("personId", personId.Value.ToString()));

        if (role is not null)
            claims.Add(new Claim("role", role));

        return new ClaimsPrincipal(new ClaimsIdentity(claims, "Test"));
    }
}
