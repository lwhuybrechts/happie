using Bunit;
using Happie.Web.Resources;
using Happie.Web.Services;
using Happie.Web.Services.Caching;
using Happie.Web.Theme;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.JSInterop;
using Moq;

namespace Happie.Web.Tests.Helpers;

/// <summary>Registers the services that the settings button, the settings modal and the layouts that host them depend on.</summary>
public static class SettingsServicesExtensions
{
    /// <summary>The app version served by the registered configuration.</summary>
    public const string AppVersion = "9.8.7.654";

    /// <summary>Registers the services with a localizer that returns each key as its value.</summary>
    public static void RegisterSettingsServices(this BunitContext context)
    {
        var localizerMock = new Mock<IStringLocalizer<AppStrings>>();
        localizerMock
            .Setup(x => x[It.IsAny<string>()])
            .Returns((string key) => new LocalizedString(key, key));
        context.Services.AddSingleton(localizerMock.Object);

        RegisterSettingsDependencies(context);
    }

    /// <summary>Registers the services with the real localization, so the resx values are used.</summary>
    public static void RegisterSettingsServicesWithRealLocalization(this BunitContext context)
    {
        context.Services.AddLocalization();

        RegisterSettingsDependencies(context);
    }

    private static void RegisterSettingsDependencies(BunitContext context)
    {
        context.JSInterop.Mode = JSRuntimeMode.Loose;

        context.Services.AddSingleton<IConfiguration>(new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["AppVersion"] = AppVersion })
            .Build());
        context.Services.AddSingleton(serviceProvider =>
            new LocaleService(serviceProvider.GetRequiredService<IJSRuntime>()));
        context.Services.AddSingleton(serviceProvider =>
            new ThemeService(serviceProvider.GetRequiredService<IJSRuntime>(), NullLogger<ThemeService>.Instance));
        context.Services.AddSingleton(new Mock<ICacheStore>().Object);
        context.Services.AddScoped<SettingsDialogService>();
        context.Services.AddScoped<SessionService>();
        context.Services.AddScoped(serviceProvider =>
            new ActiveHousemateService(serviceProvider.GetRequiredService<IJSRuntime>()));
        context.Services.AddSingleton(new LoadingIndicatorState(new Mock<IDelayService>().Object));
    }
}
