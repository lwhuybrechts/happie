using System.Net;
using System.Net.Http.Json;
using ExpectedObjects;
using Happie.Shared.Contracts;
using Happie.Shared.Domain;
using Happie.Web.Services;
using Happie.Web.Tests.Helpers;

namespace Happie.Web.Tests.Services;

public class NotificationPreferencesServiceTests
{
    private readonly List<(HttpMethod Method, string Path, string Body)> _requests = new();

    [Fact]
    public async Task LoadAsync_Success_ReturnsPreferences()
    {
        // Arrange.
        var preferences = CreatePreferences();
        var sut = CreateSut(HttpStatusCode.OK, preferences);

        // Act.
        var result = await sut.LoadAsync();

        // Assert.
        preferences.Types.ToExpectedObject().ShouldEqual(result!.Types);
    }

    [Fact]
    public async Task LoadAsync_Success_UsesGetOnPreferencesRoute()
    {
        // Arrange.
        var sut = CreateSut(HttpStatusCode.OK, CreatePreferences());

        // Act.
        await sut.LoadAsync();

        // Assert.
        (HttpMethod.Get, "/api/push/preferences").ToExpectedObject().ShouldEqual((_requests[0].Method, _requests[0].Path));
    }

    [Fact]
    public async Task LoadAsync_Success_SetsLastLoaded()
    {
        // Arrange.
        var preferences = CreatePreferences();
        var sut = CreateSut(HttpStatusCode.OK, preferences);

        // Act.
        await sut.LoadAsync();

        // Assert.
        preferences.Types.ToExpectedObject().ShouldEqual(sut.LastLoaded!.Types);
    }

    [Fact]
    public async Task LoadAsync_ServerError_ReturnsNull()
    {
        // Arrange.
        var sut = CreateSut(HttpStatusCode.InternalServerError);

        // Act.
        var result = await sut.LoadAsync();

        // Assert.
        Assert.Null(result);
    }

    [Fact]
    public async Task LoadAsync_NetworkFailure_ReturnsNull()
    {
        // Arrange.
        var sut = CreateSut(_ => throw new HttpRequestException("Offline."));

        // Act.
        var result = await sut.LoadAsync();

        // Assert.
        Assert.Null(result);
    }

    [Fact]
    public async Task LoadAsync_Failure_LeavesLastLoadedNull()
    {
        // Arrange.
        var sut = CreateSut(HttpStatusCode.InternalServerError);

        // Act.
        await sut.LoadAsync();

        // Assert.
        Assert.Null(sut.LastLoaded);
    }

    [Fact]
    public async Task LoadAsync_FailureAfterSuccess_ReturnsNull()
    {
        // Arrange.
        var sut = await CreateLoadedSutThenFailAsync(CreatePreferences(), HttpStatusCode.InternalServerError);

        // Act.
        var result = await sut.LoadAsync();

        // Assert.
        Assert.Null(result);
    }

    [Fact]
    public async Task LoadAsync_FailureAfterSuccess_KeepsPreviousLastLoaded()
    {
        // Arrange.
        var preferences = CreatePreferences();
        var sut = await CreateLoadedSutThenFailAsync(preferences, HttpStatusCode.InternalServerError);

        // Act.
        await sut.LoadAsync();

        // Assert.
        preferences.Types.ToExpectedObject().ShouldEqual(sut.LastLoaded!.Types);
    }

    [Fact]
    public async Task UpdateAsync_Success_ReturnsFullPreferences()
    {
        // Arrange.
        var preferences = CreatePreferences();
        var sut = CreateSut(HttpStatusCode.OK, preferences);

        // Act.
        var result = await sut.UpdateAsync(new List<NotificationTypePreferenceDto> { new(NotificationType.Dish, false, DateScope.TodayAndFuture) });

        // Assert.
        preferences.Types.ToExpectedObject().ShouldEqual(result!.Types);
    }

    [Fact]
    public async Task UpdateAsync_Success_SetsLastLoaded()
    {
        // Arrange.
        var preferences = CreatePreferences();
        var sut = CreateSut(HttpStatusCode.OK, preferences);

        // Act.
        await sut.UpdateAsync(new List<NotificationTypePreferenceDto> { new(NotificationType.Dish, false, DateScope.TodayAndFuture) });

        // Assert.
        preferences.Types.ToExpectedObject().ShouldEqual(sut.LastLoaded!.Types);
    }

    [Fact]
    public async Task UpdateAsync_Success_UsesPutOnPreferencesRoute()
    {
        // Arrange.
        var sut = CreateSut(HttpStatusCode.OK, CreatePreferences());

        // Act.
        await sut.UpdateAsync(new List<NotificationTypePreferenceDto> { new(NotificationType.NudgeCustom, false) });

        // Assert.
        (HttpMethod.Put, "/api/push/preferences").ToExpectedObject().ShouldEqual((_requests[0].Method, _requests[0].Path));
    }

    [Fact]
    public async Task UpdateAsync_Success_SendsListedTypesInBody()
    {
        // Arrange.
        var sut = CreateSut(HttpStatusCode.OK, CreatePreferences());

        // Act.
        await sut.UpdateAsync(new List<NotificationTypePreferenceDto> { new(NotificationType.NudgeCustom, false) });

        // Assert.
        Assert.Contains("\"types\"", _requests[0].Body);
    }

    [Fact]
    public async Task UpdateAsync_ServerError_ReturnsNull()
    {
        // Arrange.
        var sut = await CreateLoadedSutThenFailAsync(CreatePreferences(), HttpStatusCode.UnprocessableEntity);

        // Act.
        var result = await sut.UpdateAsync(new List<NotificationTypePreferenceDto> { new(NotificationType.Dish, false, DateScope.TodayAndTomorrow) });

        // Assert.
        Assert.Null(result);
    }

    [Fact]
    public async Task UpdateAsync_ServerError_KeepsLastLoaded()
    {
        // Arrange.
        var preferences = CreatePreferences();
        var sut = await CreateLoadedSutThenFailAsync(preferences, HttpStatusCode.UnprocessableEntity);

        // Act.
        await sut.UpdateAsync(new List<NotificationTypePreferenceDto> { new(NotificationType.Dish, false, DateScope.TodayAndTomorrow) });

        // Assert.
        preferences.Types.ToExpectedObject().ShouldEqual(sut.LastLoaded!.Types);
    }

    [Fact]
    public async Task UpdateAsync_NetworkFailure_ReturnsNull()
    {
        // Arrange.
        var sut = CreateSut(_ => throw new HttpRequestException("Offline."));

        // Act.
        var result = await sut.UpdateAsync(new List<NotificationTypePreferenceDto> { new(NotificationType.Dish, true, DateScope.TodayAndTomorrow) });

        // Assert.
        Assert.Null(result);
    }

    private async Task<NotificationPreferencesService> CreateLoadedSutThenFailAsync(
        NotificationPreferencesResponse preferences,
        HttpStatusCode failureStatus)
    {
        var shouldFail = false;
        var sut = CreateSut(_ => shouldFail
            ? new HttpResponseMessage(failureStatus)
            : new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(preferences) });
        await sut.LoadAsync();
        shouldFail = true;

        return sut;
    }

    private NotificationPreferencesService CreateSut(HttpStatusCode statusCode, object? responseContent = null)
    {
        return CreateSut(_ =>
        {
            var response = new HttpResponseMessage(statusCode);
            if (responseContent is not null)
                response.Content = JsonContent.Create(responseContent);

            return response;
        });
    }

    private NotificationPreferencesService CreateSut(Func<HttpRequestMessage, HttpResponseMessage> respond)
    {
        var handler = new CapturingHttpMessageHandler(request =>
        {
            var body = request.Content?.ReadAsStringAsync().GetAwaiter().GetResult() ?? string.Empty;
            _requests.Add((request.Method, request.RequestUri!.AbsolutePath, body));
            return respond(request);
        });
        var httpClient = new HttpClient(handler) { BaseAddress = new Uri("http://localhost/api/") };

        return new NotificationPreferencesService(httpClient);
    }

    private static NotificationPreferencesResponse CreatePreferences() =>
        new(new List<NotificationTypePreferenceDto>
        {
            new(NotificationType.NudgeStandard, true),
            new(NotificationType.Attendance, true, DateScope.TodayAndTomorrow),
            new(NotificationType.Dish, false, DateScope.TodayAndFuture),
        });
}
