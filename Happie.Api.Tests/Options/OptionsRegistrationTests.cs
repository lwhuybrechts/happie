using Happie.Api.Options;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

using HappieSentryOptions = Happie.Api.Options.SentryOptions;

namespace Happie.Api.Tests.Options;

/// <summary>Tests for the startup validation in <see cref="OptionsServiceCollectionExtensions"/>.</summary>
public class OptionsRegistrationTests
{
    /// <summary>A missing or blank VAPID key fails options validation at startup.</summary>
    [Theory]
    [InlineData(null, "private")]
    [InlineData("public", null)]
    [InlineData("", "private")]
    [InlineData("public", "   ")]
    [InlineData(null, null)]
    public void Vapid_MissingKey_Throws(string? publicKey, string? privateKey)
    {
        // Arrange.
        using var provider = BuildProvider(VapidValues(publicKey, privateKey), x => x.AddVapidOptions());
        var validator = provider.GetRequiredService<IStartupValidator>();

        // Act.
        var exception = Record.Exception(() => validator.Validate());

        // Assert.
        Assert.IsType<OptionsValidationException>(exception);
    }

    /// <summary>Both VAPID keys present passes startup validation and binds the values.</summary>
    [Fact]
    public void Vapid_BothKeysPresent_PassesAndBinds()
    {
        // Arrange.
        using var provider = BuildProvider(VapidValues("public", "private"), x => x.AddVapidOptions());
        var validator = provider.GetRequiredService<IStartupValidator>();

        // Act.
        validator.Validate();
        var options = provider.GetRequiredService<IOptions<VapidOptions>>().Value;

        // Assert.
        Assert.Equal("public", options.PublicKey);
        Assert.Equal("private", options.PrivateKey);
    }

    /// <summary>The Sentry DSN is optional: a missing DSN passes startup validation.</summary>
    [Fact]
    public void Sentry_MissingDsn_Passes()
    {
        // Arrange.
        using var provider = BuildProvider([], x => x.AddSentryOptions());
        var validator = provider.GetRequiredService<IStartupValidator>();

        // Act.
        validator.Validate();

        // Assert.
        Assert.Null(provider.GetRequiredService<IOptions<HappieSentryOptions>>().Value.Dsn);
    }

    /// <summary>A configured Sentry DSN passes startup validation and binds the value.</summary>
    [Fact]
    public void Sentry_DsnPresent_PassesAndBinds()
    {
        // Arrange.
        var values = new Dictionary<string, string?> { ["Sentry:Dsn"] = "https://key@example.ingest.sentry.io/1" };
        using var provider = BuildProvider(values, x => x.AddSentryOptions());
        var validator = provider.GetRequiredService<IStartupValidator>();

        // Act.
        validator.Validate();

        // Assert.
        Assert.Equal("https://key@example.ingest.sentry.io/1", provider.GetRequiredService<IOptions<HappieSentryOptions>>().Value.Dsn);
    }

    private static ServiceProvider BuildProvider(Dictionary<string, string?> values, Action<IServiceCollection> register)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(values).Build();

        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(configuration);
        register(services);

        return services.BuildServiceProvider();
    }

    private static Dictionary<string, string?> VapidValues(string? publicKey, string? privateKey)
    {
        var values = new Dictionary<string, string?>();
        if (publicKey is not null)
            values[VapidOptions.PublicKeySecretName] = publicKey;
        if (privateKey is not null)
            values[VapidOptions.PrivateKeySecretName] = privateKey;

        return values;
    }
}
