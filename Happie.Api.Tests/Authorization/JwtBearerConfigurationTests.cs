using Happie.Api.Authorization;
using Happie.Api.Options;
using Happie.Api.Tests.Middleware;
using Microsoft.IdentityModel.JsonWebTokens;

namespace Happie.Api.Tests.Authorization;

/// <summary>Unit tests for <see cref="JwtBearerConfiguration"/>, validated with the same handler as production.</summary>
public class JwtBearerConfigurationTests
{
    private const string TestSigningKey = "test-signing-key-that-is-long-enough-for-hmac-sha256";
    private const string DifferentSigningKey = "different-signing-key-that-is-long-enough-for-hmac";

    private readonly JsonWebTokenHandler _handler = new();

    /// <summary>Valid token with correct signing key is accepted by the bearer parameters.</summary>
    [Fact]
    public async Task ValidateToken_ValidToken_IsAccepted()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var token = JwtTokenFactory.Create(householdId, TestSigningKey, DateTime.UtcNow.AddDays(30));
        var validationParameters = JwtBearerConfiguration.CreateTokenValidationParameters(TestSigningKey);

        // Act.
        var result = await _handler.ValidateTokenAsync(token, validationParameters);

        // Assert.
        Assert.True(result.IsValid);
        Assert.Equal(householdId.ToString(), result.ClaimsIdentity.FindFirst("householdId")!.Value);
    }

    /// <summary>Token signed with a different key is rejected.</summary>
    [Fact]
    public async Task ValidateToken_WrongSigningKey_IsRejected()
    {
        // Arrange.
        var token = JwtTokenFactory.Create(Guid.NewGuid(), DifferentSigningKey, DateTime.UtcNow.AddDays(30));
        var validationParameters = JwtBearerConfiguration.CreateTokenValidationParameters(TestSigningKey);

        // Act.
        var result = await _handler.ValidateTokenAsync(token, validationParameters);

        // Assert.
        Assert.False(result.IsValid);
    }

    /// <summary>Expired token is rejected with zero clock skew.</summary>
    [Fact]
    public async Task ValidateToken_ExpiredToken_IsRejected()
    {
        // Arrange.
        var token = JwtTokenFactory.Create(Guid.NewGuid(), TestSigningKey, DateTime.UtcNow.AddSeconds(-1));
        var validationParameters = JwtBearerConfiguration.CreateTokenValidationParameters(TestSigningKey);

        // Act.
        var result = await _handler.ValidateTokenAsync(token, validationParameters);

        // Assert.
        Assert.False(result.IsValid);
    }

    /// <summary>Random non-JWT string is rejected.</summary>
    [Fact]
    public async Task ValidateToken_RandomString_IsRejected()
    {
        // Arrange.
        var validationParameters = JwtBearerConfiguration.CreateTokenValidationParameters(TestSigningKey);

        // Act.
        var result = await _handler.ValidateTokenAsync("not-a-jwt-token", validationParameters);

        // Assert.
        Assert.False(result.IsValid);
    }

    /// <summary>A guest-shaped token with personId and role claims validates and keeps its claims.</summary>
    [Fact]
    public async Task ValidateToken_GuestToken_KeepsPersonIdAndRoleClaims()
    {
        // Arrange.
        var personId = Guid.NewGuid();
        var token = JwtTokenFactory.Create(Guid.NewGuid(), personId, "guest", TestSigningKey, DateTime.UtcNow.AddDays(30));
        var validationParameters = JwtBearerConfiguration.CreateTokenValidationParameters(TestSigningKey);

        // Act.
        var result = await _handler.ValidateTokenAsync(token, validationParameters);

        // Assert.
        Assert.True(result.IsValid);
        Assert.Equal(personId.ToString(), result.ClaimsIdentity.FindFirst("personId")!.Value);
        Assert.Equal("guest", result.ClaimsIdentity.FindFirst("role")!.Value);
    }

    /// <summary>A token without a householdId claim still validates; the authorizer rejects it via SessionClaims.</summary>
    [Fact]
    public async Task ValidateToken_MissingHouseholdIdClaim_ValidatesButHasNoHouseholdClaim()
    {
        // Arrange.
        var token = JwtTokenFactory.CreateWithoutHouseholdClaim(TestSigningKey, DateTime.UtcNow.AddDays(30));
        var validationParameters = JwtBearerConfiguration.CreateTokenValidationParameters(TestSigningKey);

        // Act.
        var result = await _handler.ValidateTokenAsync(token, validationParameters);

        // Assert.
        Assert.True(result.IsValid);
        Assert.Null(result.ClaimsIdentity.FindFirst("householdId"));
    }

    /// <summary>A token in the legacy format (JwtSecurityTokenHandler, no iss or aud) still validates.</summary>
    [Fact]
    public async Task ValidateToken_LegacyFormatToken_IsAcceptedAndKeepsShortClaimNames()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var token = JwtTokenFactory.CreateLegacy(householdId, TestSigningKey, DateTime.UtcNow.AddDays(30));
        var validationParameters = JwtBearerConfiguration.CreateTokenValidationParameters(TestSigningKey);

        // Act.
        var result = await _handler.ValidateTokenAsync(token, validationParameters);

        // Assert.
        Assert.True(result.IsValid);
        Assert.Equal(householdId.ToString(), result.ClaimsIdentity.FindFirst("householdId")!.Value);
    }

    /// <summary>Step one: a token with a different issuer and audience still validates because neither is validated yet.</summary>
    [Fact]
    public async Task ValidateToken_DifferentIssuerAndAudience_StillAcceptedBecauseNotValidatedYet()
    {
        // Arrange.
        var token = JwtTokenFactory.Create(
            Guid.NewGuid(), null, null, TestSigningKey, DateTime.UtcNow.AddDays(30), "other-issuer", "other-audience");
        var validationParameters = JwtBearerConfiguration.CreateTokenValidationParameters(TestSigningKey);

        // Act.
        var result = await _handler.ValidateTokenAsync(token, validationParameters);

        // Assert.
        Assert.True(result.IsValid);
    }

    /// <summary>The expected issuer and audience are configured already, but not enforced.</summary>
    [Fact]
    public void CreateTokenValidationParameters_ConfiguresExpectedIssuerAndAudienceWithoutValidatingThem()
    {
        // Arrange.
        var signingKey = TestSigningKey;

        // Act.
        var validationParameters = JwtBearerConfiguration.CreateTokenValidationParameters(signingKey);

        // Assert.
        Assert.Equal(JwtOptions.DefaultIssuer, validationParameters.ValidIssuer);
        Assert.Equal(JwtOptions.DefaultAudience, validationParameters.ValidAudience);
        Assert.False(validationParameters.ValidateIssuer);
        Assert.False(validationParameters.ValidateAudience);
    }
}
