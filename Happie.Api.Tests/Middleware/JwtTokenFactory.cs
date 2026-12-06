using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Happie.Api.Tests.Middleware;

/// <summary>Factory for creating JWT tokens in authorization tests.</summary>
internal static class JwtTokenFactory
{
    /// <summary>Creates a signed JWT containing a householdId claim with the given expiry.</summary>
    internal static string Create(Guid householdId, string signingKey, DateTime expires) =>
        Create(householdId, null, null, signingKey, expires);

    /// <summary>Creates a signed JWT containing a householdId claim and optional personId and role claims.</summary>
    internal static string Create(Guid householdId, Guid? personId, string? role, string signingKey, DateTime expires) =>
        Create(householdId, personId, role, signingKey, expires, issuer: null, audience: null);

    /// <summary>Creates a signed JWT with a householdId claim, optional personId and role claims, and an optional issuer and audience.</summary>
    internal static string Create(
        Guid householdId,
        Guid? personId,
        string? role,
        string signingKey,
        DateTime expires,
        string? issuer,
        string? audience)
    {
        var claims = new List<Claim>
        {
            new("householdId", householdId.ToString()),
        };

        if (personId.HasValue)
            claims.Add(new Claim("personId", personId.Value.ToString()));

        if (role is not null)
            claims.Add(new Claim("role", role));

        var tokenDescriptor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(claims),
            Issuer = issuer,
            Audience = audience,
            Expires = expires,
            SigningCredentials = CreateCredentials(signingKey),
        };

        return new JsonWebTokenHandler().CreateToken(tokenDescriptor);
    }

    /// <summary>Creates a signed JWT without a householdId claim.</summary>
    internal static string CreateWithoutHouseholdClaim(string signingKey, DateTime expires)
    {
        var tokenDescriptor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity([new Claim("sub", "some-subject")]),
            Expires = expires,
            SigningCredentials = CreateCredentials(signingKey),
        };

        return new JsonWebTokenHandler().CreateToken(tokenDescriptor);
    }

    /// <summary>
    /// Creates a token the way the legacy login handler did: JwtSecurityToken and
    /// JwtSecurityTokenHandler, HS256, a householdId claim, an expiry, and no iss, aud, nbf or iat.
    /// </summary>
    internal static string CreateLegacy(Guid householdId, string signingKey, DateTime expires)
    {
        var claims = new[]
        {
            new Claim("householdId", householdId.ToString()),
        };

        var legacyToken = new JwtSecurityToken(
            claims: claims,
            expires: expires,
            signingCredentials: CreateCredentials(signingKey));

        return new JwtSecurityTokenHandler().WriteToken(legacyToken);
    }

    private static SigningCredentials CreateCredentials(string signingKey) =>
        new(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey)), SecurityAlgorithms.HmacSha256);
}
