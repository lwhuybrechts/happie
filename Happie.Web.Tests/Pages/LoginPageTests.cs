using Bunit;
using Happie.Web.Pages;
using Happie.Web.Resources;
using Happie.Web.Services;
using Happie.Web.Services.Caching;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Moq;
using RichardSzalay.MockHttp;
using System.Net;

namespace Happie.Web.Tests.Pages;

public class LoginPageTests : BunitContext
{
    private readonly MockHttpMessageHandler _mockHttp = new();
    private readonly Mock<IStringLocalizer<AppStrings>> _localizerMock = new();
    private readonly Mock<IConnectivityService> _connectivityServiceMock = new();

    public LoginPageTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;

        SetupLocalizer();
        _connectivityServiceMock.Setup(x => x.IsOnline).Returns(true);

        var httpClient = _mockHttp.ToHttpClient();
        httpClient.BaseAddress = new Uri("http://localhost/api/");
        Services.AddSingleton(httpClient);

        Services.AddSingleton(_localizerMock.Object);
        Services.AddScoped<LocaleService>();
        Services.AddScoped<ActiveHousemateService>();
        Services.AddSingleton(new Mock<ICacheStore>().Object);
        Services.AddSingleton(_connectivityServiceMock.Object);

        // Register SessionService so LoginPage can clear stale sessions.
        Services.AddScoped<SessionService>();
    }

    [Fact]
    public void Render_PasswordFormState_DoesNotUseVersionTracker()
    {
        // Arrange.
        // VersionTracker is not registered, so a dependency on it would make the render fail.
        var injectedTypes = typeof(LoginPage)
            .GetProperties(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic)
            .Select(x => x.PropertyType);

        // Act.
        var cut = Render<LoginPage>();

        // Assert.
        Assert.Equal((false, 1), (injectedTypes.Contains(typeof(VersionTracker)), cut.FindAll("form").Count));
    }

    [Fact]
    public void Render_PasswordFormState_ShowsLogoHeadingSubtitlePasswordFieldLockIconSubmitButtonAndLocaleToggle()
    {
        // Arrange.
        // No JWT in localStorage — bUnit JSInterop in loose mode returns default (null).

        // Act.
        var cut = Render<LoginPage>();

        // Assert.
        var logo = cut.Find(".login-logo");
        Assert.Equal("H", logo.TextContent);

        var heading = cut.Find("h1");
        Assert.Equal("Login_WelcomeHeading", heading.TextContent);

        var subtitle = cut.Find("p.login-subtitle");
        Assert.Equal("Login_Subtitle", subtitle.TextContent);

        var passwordInput = cut.Find("input[type=password]");
        Assert.NotNull(passwordInput);

        var lockIcon = cut.Find(".password-field svg");
        Assert.NotNull(lockIcon);

        var submitButton = cut.Find("button[type=submit]");
        Assert.Equal("Login_SubmitButton", submitButton.TextContent);

        var localeButtons = cut.FindAll(".locale-btn");
        Assert.Equal(2, localeButtons.Count);
        Assert.Equal("EN", localeButtons[0].TextContent);
        Assert.Equal("NL", localeButtons[1].TextContent);
    }

    [Fact]
    public async Task SubmitLoginAsync_FailedLogin_ShowsErrorAlert()
    {
        // Arrange.
        _mockHttp.When("/api/auth/login")
            .Respond(HttpStatusCode.Unauthorized);

        var cut = Render<LoginPage>();

        var passwordInput = cut.Find("input[type=password]");
        passwordInput.Change("wrong-password");

        // Act.
        var form = cut.Find("form");
        form.Submit();

        // Wait for the async operation to complete.
        cut.WaitForState(() => cut.FindAll("[role=alert]").Count > 0, TimeSpan.FromSeconds(5));

        // Assert.
        var alert = cut.Find("[role=alert]");
        Assert.NotNull(alert);
    }

    [Fact]
    public void SubmitLoginAsync_WrongPassword_ShowsErrorStyledAlert()
    {
        // Arrange.
        _mockHttp.When("/api/auth/login")
            .Respond(HttpStatusCode.Unauthorized);

        var cut = Render<LoginPage>();
        cut.Find("input[type=password]").Change("wrong-password");

        // Act.
        cut.Find("form").Submit();
        cut.WaitForState(() => cut.FindAll("[role=alert]").Count > 0, TimeSpan.FromSeconds(5));

        // Assert.
        var alert = cut.Find("[role=alert]");
        Assert.Equal("login-message login-message--error", alert.ClassName);
    }

    [Fact]
    public void SubmitLoginAsync_NetworkFailure_ShowsErrorStyledAlert()
    {
        // Arrange.
        _mockHttp.When("/api/auth/login")
            .Throw(new HttpRequestException("Network failure."));

        var cut = Render<LoginPage>();
        cut.Find("input[type=password]").Change("some-password");

        // Act.
        cut.Find("form").Submit();
        cut.WaitForState(() => cut.FindAll("[role=alert]").Count > 0, TimeSpan.FromSeconds(5));

        // Assert.
        var alert = cut.Find("[role=alert]");
        Assert.Equal("login-message login-message--error Login_NetworkError", $"{alert.ClassName} {alert.TextContent}");
    }

    [Fact]
    public void SubmitLoginAsync_Offline_ShowsWarningStyledAlert()
    {
        // Arrange.
        _connectivityServiceMock.Setup(x => x.IsOnline).Returns(false);

        var cut = Render<LoginPage>();
        cut.Find("input[type=password]").Change("some-password");

        // Act.
        cut.Find("form").Submit();
        cut.WaitForState(() => cut.FindAll("[role=alert]").Count > 0, TimeSpan.FromSeconds(5));

        // Assert.
        var alert = cut.Find("[role=alert]");
        Assert.Equal("login-message login-message--warning Error_RequiresInternet", $"{alert.ClassName} {alert.TextContent}");
    }

    [Fact]
    public async Task SubmitLoginAsync_WhileSubmitting_SubmitButtonIsDisabled()
    {
        // Arrange.
        // Set up a delayed response so _isSubmitting stays true during the request.
        var tcs = new TaskCompletionSource<HttpResponseMessage>();
        _mockHttp.When("/api/auth/login")
            .Respond(_ => tcs.Task);

        var cut = Render<LoginPage>();

        var passwordInput = cut.Find("input[type=password]");
        passwordInput.Change("test-password");

        // Act.
        var form = cut.Find("form");
        _ = cut.InvokeAsync(() => form.Submit());

        // Assert.
        var submitButton = cut.Find("button[type=submit]");
        Assert.True(submitButton.HasAttribute("disabled"));

        // Clean up — complete the pending request.
        tcs.SetResult(new HttpResponseMessage(HttpStatusCode.Unauthorized));
    }

    private void SetupLocalizer()
    {
        _localizerMock
            .Setup(x => x[It.IsAny<string>()])
            .Returns((string key) => new LocalizedString(key, key));

        _localizerMock
            .Setup(x => x[It.IsAny<string>(), It.IsAny<object[]>()])
            .Returns((string key, object[] _) => new LocalizedString(key, key));
    }
}
