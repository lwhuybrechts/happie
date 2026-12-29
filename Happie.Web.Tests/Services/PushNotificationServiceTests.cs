using System.Net;
using Happie.Web.Services;
using Happie.Web.Tests.Helpers;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace Happie.Web.Tests.Services;

public class PushNotificationServiceTests
{
    private const string ActivePersonId = "person-1";
    private const string OptOutKey = "pushOptOut:person-1";
    private const string Endpoint = "https://push.example/endpoint-1";

    private readonly FakeJsRuntime _jsRuntime = new();
    private readonly List<(HttpMethod Method, string Path, string Body)> _requests = new();
    private readonly PushNotificationService _sut;

    private HttpStatusCode _responseStatus = HttpStatusCode.OK;

    public PushNotificationServiceTests()
    {
        var handler = new CapturingHttpMessageHandler(request =>
        {
            var body = request.Content?.ReadAsStringAsync().GetAwaiter().GetResult() ?? string.Empty;
            _requests.Add((request.Method, request.RequestUri!.AbsolutePath, body));
            return new HttpResponseMessage(_responseStatus);
        });
        var httpClient = new HttpClient(handler) { BaseAddress = new Uri("http://localhost/api/") };
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["VapidPublicKey"] = "vapid-public-key" })
            .Build();

        _sut = new PushNotificationService(
            _jsRuntime,
            httpClient,
            new LocaleService(_jsRuntime),
            configuration,
            NullLogger<PushNotificationService>.Instance);
    }

    [Theory]
    [InlineData("unsupported", null, false, PushStatus.Unsupported)]
    [InlineData("denied", null, false, PushStatus.Denied)]
    [InlineData("default", null, false, PushStatus.NotEnabled)]
    [InlineData("granted", Endpoint, false, PushStatus.Enabled)]
    [InlineData("granted", null, false, PushStatus.NotEnabled)]
    [InlineData("granted", null, true, PushStatus.NotEnabled)]
    [InlineData("granted", Endpoint, true, PushStatus.NotEnabled)]
    public async Task GetStatusAsync_PermissionEndpointAndOptOut_ReturnsStatus(
        string permissionState,
        string? endpoint,
        bool isOptedOut,
        PushStatus expectedStatus)
    {
        // Arrange.
        SetupActivePerson(ActivePersonId);
        SetupPermissionState(permissionState);
        SetupBrowserEndpoint(endpoint);
        SetupOptOut(isOptedOut);

        // Act.
        var status = await _sut.GetStatusAsync();

        // Assert.
        Assert.Equal(expectedStatus, status);
    }

    [Fact]
    public async Task GetStatusAsync_OptOutOfOtherPerson_ReturnsEnabled()
    {
        // Arrange.
        SetupActivePerson("person-2");
        SetupPermissionState("granted");
        SetupBrowserEndpoint(Endpoint);
        SetupOptOut(true);

        // Act.
        var status = await _sut.GetStatusAsync();

        // Assert.
        Assert.Equal(PushStatus.Enabled, status);
    }

    [Fact]
    public async Task GetStatusAsync_JsInteropFails_ReturnsNotEnabled()
    {
        // Arrange.
        _jsRuntime.SetFailure("happie.getPushPermissionState", new InvalidOperationException("Interop failed."));

        // Act.
        var status = await _sut.GetStatusAsync();

        // Assert.
        Assert.Equal(PushStatus.NotEnabled, status);
    }

    [Fact]
    public async Task EnableAsync_PermissionGrantedAndRegistrationSucceeds_ReturnsEnabled()
    {
        // Arrange.
        SetupActivePerson(ActivePersonId);
        SetupPermissionState("granted");
        SetupSubscription();

        // Act.
        var status = await _sut.EnableAsync();

        // Assert.
        Assert.Equal(PushStatus.Enabled, status);
    }

    [Fact]
    public async Task EnableAsync_PermissionGranted_PostsSubscriptionToBackend()
    {
        // Arrange.
        SetupActivePerson(ActivePersonId);
        SetupPermissionState("granted");
        SetupSubscription();

        // Act.
        await _sut.EnableAsync();

        // Assert.
        Assert.Contains(_requests, x => x.Method == HttpMethod.Post && x.Path == "/api/push/subscribe" && x.Body.Contains(Endpoint));
    }

    [Fact]
    public async Task EnableAsync_OptedOut_ClearsOptOutFlag()
    {
        // Arrange.
        SetupActivePerson(ActivePersonId);
        SetupPermissionState("granted");
        SetupSubscription();
        SetupOptOut(true);

        // Act.
        await _sut.EnableAsync();

        // Assert.
        Assert.Contains(
            _jsRuntime.Invocations,
            x => x.Identifier == "localStorage.removeItem" && x.Arguments[0]?.ToString() == OptOutKey);
    }

    [Fact]
    public async Task EnableAsync_PermissionDefaultAndAccepted_RequestsPermissionAndReturnsEnabled()
    {
        // Arrange.
        SetupActivePerson(ActivePersonId);
        SetupPermissionState("default");
        SetupPermissionRequestResult("granted");
        SetupSubscription();

        // Act.
        var status = await _sut.EnableAsync();

        // Assert.
        Assert.Equal(PushStatus.Enabled, status);
    }

    [Fact]
    public async Task EnableAsync_PermissionDefaultAndDeclined_ReturnsDenied()
    {
        // Arrange.
        SetupActivePerson(ActivePersonId);
        SetupPermissionState("default");
        SetupPermissionRequestResult("denied");

        // Act.
        var status = await _sut.EnableAsync();

        // Assert.
        Assert.Equal(PushStatus.Denied, status);
    }

    [Fact]
    public async Task EnableAsync_PermissionDefaultAndDeclined_DoesNotSubscribe()
    {
        // Arrange.
        SetupActivePerson(ActivePersonId);
        SetupPermissionState("default");
        SetupPermissionRequestResult("denied");

        // Act.
        await _sut.EnableAsync();

        // Assert.
        Assert.DoesNotContain(_jsRuntime.Invocations, x => x.Identifier == "happie.subscribePush");
    }

    [Fact]
    public async Task EnableAsync_PermissionPromptDismissed_ReturnsNotEnabled()
    {
        // Arrange.
        SetupActivePerson(ActivePersonId);
        SetupPermissionState("default");
        SetupPermissionRequestResult("default");

        // Act.
        var status = await _sut.EnableAsync();

        // Assert.
        Assert.Equal(PushStatus.NotEnabled, status);
    }

    [Fact]
    public async Task EnableAsync_PermissionDenied_ReturnsDenied()
    {
        // Arrange.
        SetupActivePerson(ActivePersonId);
        SetupPermissionState("denied");

        // Act.
        var status = await _sut.EnableAsync();

        // Assert.
        Assert.Equal(PushStatus.Denied, status);
    }

    [Fact]
    public async Task EnableAsync_PushUnsupported_ReturnsUnsupported()
    {
        // Arrange.
        SetupActivePerson(ActivePersonId);
        SetupPermissionState("unsupported");

        // Act.
        var status = await _sut.EnableAsync();

        // Assert.
        Assert.Equal(PushStatus.Unsupported, status);
    }

    [Fact]
    public async Task EnableAsync_BackendRegistrationFails_ReturnsNotEnabled()
    {
        // Arrange.
        SetupActivePerson(ActivePersonId);
        SetupPermissionState("granted");
        SetupSubscription();
        _responseStatus = HttpStatusCode.InternalServerError;

        // Act.
        var status = await _sut.EnableAsync();

        // Assert.
        Assert.Equal(PushStatus.NotEnabled, status);
    }

    [Fact]
    public async Task EnableAsync_BrowserSubscriptionFails_ReturnsNotEnabled()
    {
        // Arrange.
        SetupActivePerson(ActivePersonId);
        SetupPermissionState("granted");
        _jsRuntime.SetFailure("happie.subscribePush", new InvalidOperationException("Subscribe failed."));

        // Act.
        var status = await _sut.EnableAsync();

        // Assert.
        Assert.Equal(PushStatus.NotEnabled, status);
    }

    [Fact]
    public async Task DisableAsync_Subscribed_SetsOptOutFlagBeforeUnsubscribing()
    {
        // Arrange.
        SetupActivePerson(ActivePersonId);
        SetupUnsubscribeEndpoint(Endpoint);

        // Act.
        await _sut.DisableAsync();

        // Assert.
        var identifiers = _jsRuntime.Invocations
            .Where(x => x.Identifier == "localStorage.setItem" || x.Identifier == "happie.unsubscribePush")
            .Select(x => x.Identifier)
            .ToList();
        Assert.Equal(new List<string> { "localStorage.setItem", "happie.unsubscribePush" }, identifiers);
    }

    [Fact]
    public async Task DisableAsync_Subscribed_StoresOptOutFlagForActivePerson()
    {
        // Arrange.
        SetupActivePerson(ActivePersonId);
        SetupUnsubscribeEndpoint(Endpoint);

        // Act.
        await _sut.DisableAsync();

        // Assert.
        Assert.Contains(
            _jsRuntime.Invocations,
            x => x.Identifier == "localStorage.setItem"
                && x.Arguments[0]?.ToString() == OptOutKey
                && x.Arguments[1]?.ToString() == "true");
    }

    [Fact]
    public async Task DisableAsync_Subscribed_DeletesSubscriptionOfThisEndpointOnBackend()
    {
        // Arrange.
        SetupActivePerson(ActivePersonId);
        SetupUnsubscribeEndpoint(Endpoint);

        // Act.
        await _sut.DisableAsync();

        // Assert.
        Assert.Contains(_requests, x => x.Method == HttpMethod.Post && x.Path == "/api/push/unsubscribe" && x.Body.Contains(Endpoint));
    }

    [Fact]
    public async Task DisableAsync_BackendFails_DoesNotThrow()
    {
        // Arrange.
        SetupActivePerson(ActivePersonId);
        SetupUnsubscribeEndpoint(Endpoint);
        _responseStatus = HttpStatusCode.InternalServerError;

        // Act.
        var exception = await Record.ExceptionAsync(() => _sut.DisableAsync());

        // Assert.
        Assert.Null(exception);
    }

    [Fact]
    public async Task CheckPermissionStateAsync_GrantedAndOptedOut_DoesNotSubscribe()
    {
        // Arrange.
        SetupActivePerson(ActivePersonId);
        SetupPermissionState("granted");
        SetupSubscription();
        SetupOptOut(true);

        // Act.
        await _sut.CheckPermissionStateAsync();

        // Assert.
        Assert.DoesNotContain(_jsRuntime.Invocations, x => x.Identifier == "happie.subscribePush");
    }

    [Fact]
    public async Task CheckPermissionStateAsync_GrantedAndNotOptedOut_Subscribes()
    {
        // Arrange.
        SetupActivePerson(ActivePersonId);
        SetupPermissionState("granted");
        SetupSubscription();

        // Act.
        await _sut.CheckPermissionStateAsync();

        // Assert.
        Assert.Contains(_jsRuntime.Invocations, x => x.Identifier == "happie.subscribePush");
    }

    [Fact]
    public async Task ReRegisterSubscriptionAsync_OptedOut_RemovesBrowserSubscription()
    {
        // Arrange.
        SetupActivePerson(ActivePersonId);
        SetupPermissionState("granted");
        SetupSubscription();
        SetupOptOut(true);
        SetupUnsubscribeEndpoint(Endpoint);

        // Act.
        await _sut.ReRegisterSubscriptionAsync();

        // Assert.
        Assert.Contains(_jsRuntime.Invocations, x => x.Identifier == "happie.unsubscribePush");
    }

    [Fact]
    public async Task ReRegisterSubscriptionAsync_OptedOut_DoesNotSubscribe()
    {
        // Arrange.
        SetupActivePerson(ActivePersonId);
        SetupPermissionState("granted");
        SetupSubscription();
        SetupOptOut(true);
        SetupUnsubscribeEndpoint(Endpoint);

        // Act.
        await _sut.ReRegisterSubscriptionAsync();

        // Assert.
        Assert.DoesNotContain(_jsRuntime.Invocations, x => x.Identifier == "happie.subscribePush");
    }

    private void SetupActivePerson(string personId)
    {
        _jsRuntime.SetResult("localStorage.getItem", personId, "activeHousemateId");
    }

    private void SetupPermissionState(string permissionState)
    {
        _jsRuntime.SetResult("happie.getPushPermissionState", permissionState);
    }

    private void SetupPermissionRequestResult(string result)
    {
        _jsRuntime.SetResult("happie.requestPushPermission", result);
    }

    private void SetupBrowserEndpoint(string? endpoint)
    {
        _jsRuntime.SetResult("happie.getPushEndpoint", endpoint);
    }

    private void SetupUnsubscribeEndpoint(string? endpoint)
    {
        _jsRuntime.SetResult("happie.unsubscribePush", endpoint);
    }

    private void SetupOptOut(bool isOptedOut)
    {
        _jsRuntime.SetResult("localStorage.getItem", isOptedOut ? "true" : null, OptOutKey);
    }

    private void SetupSubscription()
    {
        _jsRuntime.SetResult("happie.subscribePush", new { endpoint = Endpoint, p256dh = "p256dh-key", auth = "auth-key" });
    }
}
