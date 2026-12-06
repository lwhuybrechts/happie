using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Happie.Api.Options;

/// <summary>Service registration for the options classes that are validated at startup.</summary>
public static class OptionsServiceCollectionExtensions
{
    /// <summary>
    /// Registers <see cref="VapidOptions"/> from the <c>VapidPublicKey</c> and <c>VapidPrivateKey</c>
    /// secrets. DataAnnotations are validated at startup, so a missing key stops the host.
    /// Expects an <see cref="IConfiguration"/> that holds both secrets.
    /// </summary>
    public static IServiceCollection AddVapidOptions(this IServiceCollection services)
    {
        services
            .AddOptions<VapidOptions>()
            .Configure<IConfiguration>((options, configuration) =>
            {
                options.PublicKey = configuration[VapidOptions.PublicKeySecretName] ?? string.Empty;
                options.PrivateKey = configuration[VapidOptions.PrivateKeySecretName] ?? string.Empty;
            })
            .ValidateDataAnnotations()
            .ValidateOnStart();

        return services;
    }

    /// <summary>
    /// Registers <see cref="SentryOptions"/> from the <c>Sentry</c> configuration section.
    /// The DSN is optional: without it Sentry stays disabled, so local development and tests
    /// do not need one. DataAnnotations are still validated at startup.
    /// </summary>
    public static IServiceCollection AddSentryOptions(this IServiceCollection services)
    {
        services
            .AddOptions<SentryOptions>()
            .BindConfiguration(SentryOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        return services;
    }
}
