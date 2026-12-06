using Happie.Api.Authorization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Happie.Api.Tests.Authorization;

/// <summary>Tests for the startup validation in <see cref="AuthorizationServiceCollectionExtensions"/>.</summary>
public class AuthorizationRegistrationTests
{
    /// <summary>A missing or blank JwtSigningKey fails options validation at startup.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void StartupValidation_MissingSigningKey_Throws(string? signingKey)
    {
        // Arrange.
        using var provider = BuildProvider(signingKey);
        var validator = provider.GetRequiredService<IStartupValidator>();

        // Act.
        var exception = Record.Exception(() => validator.Validate());

        // Assert.
        Assert.IsType<OptionsValidationException>(exception);
    }

    /// <summary>A present JwtSigningKey passes startup validation.</summary>
    [Fact]
    public void StartupValidation_SigningKeyPresent_Passes()
    {
        // Arrange.
        using var provider = BuildProvider("a-signing-key-that-is-long-enough-for-hmac-sha256");
        var validator = provider.GetRequiredService<IStartupValidator>();

        // Act.
        var exception = Record.Exception(() => validator.Validate());

        // Assert.
        Assert.Null(exception);
    }

    private static ServiceProvider BuildProvider(string? signingKey)
    {
        var values = new Dictionary<string, string?>();
        if (signingKey is not null)
            values["JwtSigningKey"] = signingKey;

        var configuration = new ConfigurationBuilder().AddInMemoryCollection(values).Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddFunctionsAuthorization();

        return services.BuildServiceProvider();
    }
}
