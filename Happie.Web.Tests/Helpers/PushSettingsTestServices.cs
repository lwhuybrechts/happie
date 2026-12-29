using System.Net;
using System.Net.Http.Json;
using Bunit;
using Happie.Shared.Contracts;
using Happie.Shared.Domain;
using Happie.Web.Resources;
using Happie.Web.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using RichardSzalay.MockHttp;

namespace Happie.Web.Tests.Helpers;

/// <summary>
/// Registers the real push services of the push notification settings with fake browser and HTTP backends,
/// and offers setup helpers for the status, the preferences and the connectivity.
/// </summary>
public class PushSettingsTestServices
{
    private const string PreferencesUrl = "http://localhost/api/push/preferences";

    private PushSettingsTestServices(
        FakeJsRuntime pushJs,
        RichardSzalay.MockHttp.MockHttpMessageHandler http,
        Mock<IConnectivityService> connectivity,
        NotificationPreferencesService preferences)
    {
        PushJs = pushJs;
        Http = http;
        Connectivity = connectivity;
        Preferences = preferences;
    }

    /// <summary>The fake browser used by the push notification service.</summary>
    public FakeJsRuntime PushJs { get; }

    /// <summary>The fake HTTP backend.</summary>
    public RichardSzalay.MockHttp.MockHttpMessageHandler Http { get; }

    /// <summary>The connectivity service mock. It is online by default.</summary>
    public Mock<IConnectivityService> Connectivity { get; }

    /// <summary>The registered preferences service.</summary>
    public NotificationPreferencesService Preferences { get; }

    /// <summary>The JSON bodies of the save requests that were answered by <see cref="SetupSavePreferences"/>.</summary>
    public List<string> SavedRequestBodies { get; } = [];

    /// <summary>Registers the push services, an English localizer and the connectivity mock on the context.</summary>
    public static PushSettingsTestServices Register(BunitContext context)
    {
        var pushJs = new FakeJsRuntime();
        var http = new RichardSzalay.MockHttp.MockHttpMessageHandler();
        var httpClient = http.ToHttpClient();
        httpClient.BaseAddress = new Uri("http://localhost/api/");
        var connectivity = new Mock<IConnectivityService>();
        connectivity.Setup(x => x.IsOnline).Returns(true);

        var pushService = new PushNotificationService(
            pushJs,
            httpClient,
            new LocaleService(pushJs),
            new ConfigurationBuilder().Build(),
            NullLogger<PushNotificationService>.Instance);
        var preferences = new NotificationPreferencesService(httpClient);

        context.Services.AddSingleton(httpClient);
        context.Services.AddSingleton(pushService);
        context.Services.AddSingleton(preferences);
        context.Services.AddSingleton(connectivity.Object);

        // The last registration wins, so this replaces a key-returning localizer registered earlier.
        context.Services.AddSingleton<IStringLocalizer<AppStrings>>(new EnglishStringLocalizer());

        return new PushSettingsTestServices(pushJs, http, connectivity, preferences);
    }

    /// <summary>Creates preferences for all types: everything enabled except the listed types.</summary>
    public static NotificationPreferencesResponse CreatePreferences(params NotificationType[] disabledTypes) =>
        new(Enum.GetValues<NotificationType>()
            .Select(x => new NotificationTypePreferenceDto(
                x,
                !disabledTypes.Contains(x),
                x is NotificationType.NudgeStandard or NotificationType.NudgeCustom ? null : DateScope.TodayAndTomorrow))
            .ToList());

    /// <summary>Makes the device report the given push permission and subscription endpoint.</summary>
    public void SetupPushStatus(string permissionState, string? endpoint = null)
    {
        PushJs.SetResult("happie.getPushPermissionState", permissionState);
        PushJs.SetResult("happie.getPushEndpoint", endpoint);
    }

    /// <summary>Makes loading the preferences succeed with the given preferences.</summary>
    public void SetupLoadPreferences(NotificationPreferencesResponse preferences)
    {
        Http.When(HttpMethod.Get, PreferencesUrl)
            .Respond(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(preferences) });
    }

    /// <summary>Makes loading the preferences fail.</summary>
    public void SetupLoadFailure()
    {
        Http.When(HttpMethod.Get, PreferencesUrl).Respond(HttpStatusCode.InternalServerError);
    }

    /// <summary>Makes saving the preferences succeed with the given merged preferences.</summary>
    public void SetupSavePreferences(NotificationPreferencesResponse saved)
    {
        Http.When(HttpMethod.Put, PreferencesUrl)
            .Respond(async request =>
            {
                SavedRequestBodies.Add(await request.Content!.ReadAsStringAsync());
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(saved) };
            });
    }

    /// <summary>Makes saving the preferences fail.</summary>
    public void SetupSaveFailure()
    {
        Http.When(HttpMethod.Put, PreferencesUrl).Respond(HttpStatusCode.InternalServerError);
    }

    /// <summary>Makes the app offline for components that are rendered afterwards.</summary>
    public void SetupOffline()
    {
        Connectivity.Setup(x => x.IsOnline).Returns(false);
    }
}
