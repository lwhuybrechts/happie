using System.Text;
using Happie.Api.Options;
using Microsoft.IdentityModel.Tokens;

namespace Happie.Api.Authorization;

/// <summary>
/// Creates the JWT bearer token validation parameters from the HMAC signing key loaded from
/// Key Vault. The validation semantics match the previous JwtMiddleware: signature, lifetime
/// with zero clock skew, no issuer or audience validation (yet).
/// </summary>
public static class JwtBearerConfiguration
{
    /// <summary>Creates the token validation parameters for the given HMAC signing key.</summary>
    /// <remarks>
    /// Tokens issued before issuer and audience were added carry neither claim and live for up to
    /// 30 days. Switch <c>ValidateIssuer</c> and <c>ValidateAudience</c> to true no earlier than
    /// 30 days after the change that added iss and aud to new tokens has been deployed.
    /// This is a separate follow-up after the guest attendance release, not part of that feature.
    /// It must be added later, together with tests that tokens without iss or aud are rejected.
    /// </remarks>
    public static TokenValidationParameters CreateTokenValidationParameters(
        string signingKey,
        string issuer = JwtOptions.DefaultIssuer,
        string audience = JwtOptions.DefaultAudience)
    {
        var securityKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey));

        return new TokenValidationParameters
        {
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = securityKey,

            // The expected values are configured already, so enabling validation is a two-line change.
            ValidIssuer = issuer,
            ValidAudience = audience,

            // Not validated yet, see the remarks on this method.
            ValidateIssuer = false,
            ValidateAudience = false,
            ValidateLifetime = true,
            ClockSkew = TimeSpan.Zero,

            // Tokens use the short "role" claim name, so IsInRole and Authorize(Roles) work.
            RoleClaimType = SessionClaims.RoleClaim,
        };
    }
}
