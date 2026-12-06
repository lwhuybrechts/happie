using System.ComponentModel.DataAnnotations;

namespace Happie.Api.Options;

/// <summary>Options for JWT signing, bound from the JwtSigningKey Key Vault secret.</summary>
public class JwtOptions
{
    public const string SectionName = "Jwt";

    /// <summary>The Key Vault secret name used to populate this option at startup.</summary>
    public const string KeyVaultSecretName = "JwtSigningKey";

    /// <summary>The default issuer (iss claim) of newly issued tokens. Not a secret.</summary>
    public const string DefaultIssuer = "happie-api";

    /// <summary>The default audience (aud claim) of newly issued tokens. Not a secret.</summary>
    public const string DefaultAudience = "happie-web";

    [Required(ErrorMessage = "Jwt:SigningKey is required.")]
    public string SigningKey { get; set; } = string.Empty;

    /// <summary>The issuer (iss claim) set on newly issued tokens.</summary>
    [Required(ErrorMessage = "Jwt:Issuer is required.")]
    public string Issuer { get; set; } = DefaultIssuer;

    /// <summary>The audience (aud claim) set on newly issued tokens.</summary>
    [Required(ErrorMessage = "Jwt:Audience is required.")]
    public string Audience { get; set; } = DefaultAudience;
}
