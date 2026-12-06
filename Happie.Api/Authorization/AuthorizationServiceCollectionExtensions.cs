using Happie.Api.Options;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Happie.Api.Authorization;

/// <summary>Service registration for the ASP.NET Core authentication and authorization used by the functions.</summary>
public static class AuthorizationServiceCollectionExtensions
{
    /// <summary>
    /// Registers the JWT signing options (validated at startup), JWT bearer authentication, and
    /// the authorization policies. The default policy requires an authenticated user who is not a
    /// guest, so functions without a declared policy deny guests. The <c>AllowGuests</c> policy
    /// only requires an authenticated user. Expects an <see cref="IConfiguration"/> that holds the
    /// <c>JwtSigningKey</c> secret.
    /// </summary>
    public static IServiceCollection AddFunctionsAuthorization(this IServiceCollection services)
    {
        services
            .AddOptions<JwtOptions>()
            .Configure<IConfiguration>((options, configuration) =>
                options.SigningKey = configuration[JwtOptions.KeyVaultSecretName] ?? string.Empty)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer();

        services
            .AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtOptions>>((options, jwtOptions) =>
            {
                // Keep custom claims (householdId, personId, role) under their short wire names.
                options.MapInboundClaims = false;
                options.TokenValidationParameters = JwtBearerConfiguration.CreateTokenValidationParameters(
                    jwtOptions.Value.SigningKey,
                    jwtOptions.Value.Issuer,
                    jwtOptions.Value.Audience);
            });

        // Housemate tokens predate the role claim, so the default policy denies guests instead of
        // requiring a positive housemate role.
        var defaultPolicy = new AuthorizationPolicyBuilder(JwtBearerDefaults.AuthenticationScheme)
            .RequireAuthenticatedUser()
            .RequireAssertion(x => !SessionClaims.IsGuest(x.User))
            .Build();

        services
            .AddAuthorizationBuilder()
            .SetDefaultPolicy(defaultPolicy)
            .AddPolicy(AuthorizationPolicies.AllowGuests, policy => policy
                .AddAuthenticationSchemes(JwtBearerDefaults.AuthenticationScheme)
                .RequireAuthenticatedUser());

        services.AddSingleton<FunctionAuthorizationMetadataResolver>();
        services.AddScoped<FunctionSessionAuthorizer>();

        return services;
    }
}
