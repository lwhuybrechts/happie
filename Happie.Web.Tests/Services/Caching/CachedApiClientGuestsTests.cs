using System.Net;
using System.Text.Json;
using ExpectedObjects;
using Happie.Shared.Contracts;
using Happie.Shared.Domain;
using Happie.Web.Services;
using Happie.Web.Services.Caching;
using Happie.Web.Tests.Helpers;
using Microsoft.JSInterop;
using Moq;
using RichardSzalay.MockHttp;

namespace Happie.Web.Tests.Services.Caching;

public class CachedApiClientGuestsTests
{
    private readonly Mock<ICacheStore> _cacheStoreMock = new();
    private readonly Mock<IMutationQueue> _mutationQueueMock = new();
    private readonly Mock<IConnectivityService> _connectivityServiceMock = new();
    private readonly Mock<IJSRuntime> _jsRuntimeMock = new();
    private readonly RichardSzalay.MockHttp.MockHttpMessageHandler _mockHttp = new();
    private readonly FakeNavigationManager _navigationManager = new();
    private readonly CachedApiClient _sut;

    private const string HouseholdId = "test-household-id";
    private const string Date = "2025-06-15";

    public CachedApiClientGuestsTests()
    {
        var httpClient = _mockHttp.ToHttpClient();
        httpClient.BaseAddress = new Uri("http://localhost/api/");

        SetupLocalStorageGetItem("householdId", HouseholdId);
        SetupConnectivityOnline();

        var sessionService = new SessionService(_jsRuntimeMock.Object, _navigationManager, _cacheStoreMock.Object);

        _sut = new CachedApiClient(
            _cacheStoreMock.Object,
            _mutationQueueMock.Object,
            _connectivityServiceMock.Object,
            httpClient,
            _jsRuntimeMock.Object,
            _navigationManager,
            sessionService);
    }

    [Fact]
    public async Task GetGuestsAsync_ColdCacheAndOffline_ReturnsIsColdCacheTrue()
    {
        // Arrange.
        SetupConnectivityOffline();
        SetupGuestCacheReturnsNull();

        // Act.
        var result = await _sut.GetGuestsAsync();

        // Assert.
        Assert.Equal(new GuestsFetchResult(null, true, false), result);
    }

    [Fact]
    public async Task GetGuestsAsync_ColdCacheAndOnline_FetchesAndCachesGuests()
    {
        // Arrange.
        var guests = CreateGuests();
        SetupGuestCacheReturnsNull();
        SetupGetGuests(guests);

        // Act.
        var result = await _sut.GetGuestsAsync();

        // Assert.
        Assert.Equal(guests, result.Guests);
        _cacheStoreMock.Verify(x => x.PutGuestsAsync(HouseholdId, It.IsAny<string>()), Times.Once);
    }

    [Fact]
    public async Task GetGuestsAsync_CachedEntryAndOffline_ReturnsCachedGuestsWithoutRequest()
    {
        // Arrange.
        var guests = CreateGuests();
        SetupConnectivityOffline();
        SetupGuestCacheReturns(guests);

        // Act.
        var result = await _sut.GetGuestsAsync();

        // Assert.
        Assert.Equal(guests, result.Guests);
        _mockHttp.VerifyNoOutstandingRequest();
    }

    [Fact]
    public async Task GetGuestsAsync_ColdCacheAndServerError_ReturnsHasError()
    {
        // Arrange.
        SetupGuestCacheReturnsNull();
        _mockHttp.When(HttpMethod.Get, "http://localhost/api/guests").Respond(HttpStatusCode.InternalServerError);

        // Act.
        var result = await _sut.GetGuestsAsync();

        // Assert.
        Assert.Equal(new GuestsFetchResult(null, false, true), result);
    }

    [Fact]
    public async Task CreateGuestAsync_Created_ReturnsGuestAndRefreshesGuestCache()
    {
        // Arrange.
        var guest = CreateGuests()[0];
        _mockHttp
            .When(HttpMethod.Post, "http://localhost/api/guests")
            .Respond(HttpStatusCode.Created, "application/json", JsonSerializer.Serialize(guest));
        SetupGetGuests(new List<GuestDto> { guest });

        // Act.
        var result = await _sut.CreateGuestAsync("Alice", null);

        // Assert.
        Assert.Equal(new GuestMutationResult(true, guest, null, null), result);
        _cacheStoreMock.Verify(x => x.PutGuestsAsync(HouseholdId, It.IsAny<string>()), Times.Once);
    }

    [Fact]
    public async Task CreateGuestAsync_ValidationError_ReturnsErrorCodeAndMessage()
    {
        // Arrange.
        var error = new ApiErrorResponse("Password already in use.", "VALIDATION_ERROR");
        _mockHttp
            .When(HttpMethod.Post, "http://localhost/api/guests")
            .Respond(HttpStatusCode.UnprocessableEntity, "application/json", JsonSerializer.Serialize(error));

        // Act.
        var result = await _sut.CreateGuestAsync("Alice", "a-password-that-is-taken");

        // Assert.
        Assert.Equal(new GuestMutationResult(false, null, "VALIDATION_ERROR", "Password already in use."), result);
    }

    [Fact]
    public async Task CreateGuestAsync_Offline_ReturnsFailureWithoutRequest()
    {
        // Arrange.
        SetupConnectivityOffline();

        // Act.
        var result = await _sut.CreateGuestAsync("Alice", null);

        // Assert.
        Assert.Equal(new GuestMutationResult(false, null, null, null), result);
    }

    [Fact]
    public async Task UpdateGuestAsync_ColorConflict_ReturnsConflictCode()
    {
        // Arrange.
        var guestId = Guid.NewGuid();
        var error = new ApiErrorResponse("This color is already in use by another person.", "COLOR_CONFLICT");
        _mockHttp
            .When(HttpMethod.Put, $"http://localhost/api/guests/{guestId}")
            .Respond(HttpStatusCode.Conflict, "application/json", JsonSerializer.Serialize(error));

        // Act.
        var result = await _sut.UpdateGuestAsync(guestId, null, "#FF0000");

        // Assert.
        Assert.Equal(new GuestMutationResult(false, null, "COLOR_CONFLICT", "This color is already in use by another person."), result);
    }

    [Fact]
    public async Task ReorderGuestsAsync_NoContent_ReturnsTrueAndRefreshesGuestCache()
    {
        // Arrange.
        _mockHttp.When(HttpMethod.Post, "http://localhost/api/guests/reorder").Respond(HttpStatusCode.NoContent);
        SetupGetGuests(CreateGuests());

        // Act.
        var result = await _sut.ReorderGuestsAsync(new List<Guid> { Guid.NewGuid() });

        // Assert.
        Assert.True(result);
        _cacheStoreMock.Verify(x => x.PutGuestsAsync(HouseholdId, It.IsAny<string>()), Times.Once);
    }

    [Fact]
    public async Task DeleteGuestAsync_NotFound_ReturnsFalseAndKeepsGuestCache()
    {
        // Arrange.
        var guestId = Guid.NewGuid();
        _mockHttp.When(HttpMethod.Delete, $"http://localhost/api/guests/{guestId}").Respond(HttpStatusCode.NotFound);

        // Act.
        var result = await _sut.DeleteGuestAsync(guestId);

        // Assert.
        Assert.False(result);
        _cacheStoreMock.Verify(x => x.PutGuestsAsync(It.IsAny<string>(), It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task AddGuestToDayAsync_NoContent_ReturnsTrueAndRefetchesDayPlan()
    {
        // Arrange.
        var guestId = Guid.NewGuid();
        _mockHttp.When(HttpMethod.Post, $"http://localhost/api/days/{Date}/guests").Respond(HttpStatusCode.NoContent);
        SetupGetDayPlan();

        // Act.
        var result = await _sut.AddGuestToDayAsync(Date, guestId);

        // Assert.
        Assert.True(result);
        _cacheStoreMock.Verify(x => x.PutDayPlanAsync(HouseholdId, Date, It.IsAny<string>()), Times.Once);
    }

    [Fact]
    public async Task RemoveGuestFromDayAsync_NoContent_DeletesCachedCalendarMonth()
    {
        // Arrange.
        var guestId = Guid.NewGuid();
        _mockHttp.When(HttpMethod.Delete, $"http://localhost/api/days/{Date}/guests/{guestId}").Respond(HttpStatusCode.NoContent);
        SetupGetDayPlan();

        // Act.
        await _sut.RemoveGuestFromDayAsync(Date, guestId);

        // Assert.
        _cacheStoreMock.Verify(x => x.DeleteCalendarAsync(HouseholdId, "2025-06"), Times.Once);
    }

    [Fact]
    public async Task SaveGuestChefStatusAsync_Forbidden_ReturnsFalseAndKeepsCaches()
    {
        // Arrange.
        var guestId = Guid.NewGuid();
        _mockHttp.When(HttpMethod.Put, $"http://localhost/api/days/{Date}/guests/{guestId}/chef").Respond(HttpStatusCode.Forbidden);

        // Act.
        var result = await _sut.SaveGuestChefStatusAsync(Date, guestId, true);

        // Assert.
        Assert.False(result);
        _cacheStoreMock.Verify(x => x.PutDayPlanAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task AddGuestToDayAsync_Offline_QueuesMutationAndAddsGuestToCachedDayPlan()
    {
        // Arrange.
        var guest = CreateGuests()[0];
        SetupConnectivityOffline();
        SetupGuestCacheReturns(new List<GuestDto> { guest });
        SetupDayPlanCacheReturns(new List<AttendanceDto>());
        var storedDayPlan = SetupCaptureDayPlanPut();

        // Act.
        var result = await _sut.AddGuestToDayAsync(Date, guest.Id);

        // Assert.
        Assert.True(result);
        _mutationQueueMock.Verify(x => x.EnqueueAsync(HouseholdId, It.Is<QueuedMutation>(y =>
            y.Method == "POST" && y.Url == $"days/{Date}/guests" && y.MutationType == "attendance")), Times.Once);
        new AttendanceDto(guest.Id, guest.Name, guest.Color, AttendanceStatus.EatingIn, false)
            .ToExpectedObject()
            .ShouldEqual(JsonSerializer.Deserialize<DayPlanResponse>(storedDayPlan.Value!)!.GuestAttendance!.Single());
        _mockHttp.VerifyNoOutstandingRequest();
    }

    [Fact]
    public async Task RemoveGuestFromDayAsync_Offline_QueuesMutationAndRemovesGuestAndCommentFromCachedDayPlan()
    {
        // Arrange.
        var guest = CreateGuests()[0];
        SetupConnectivityOffline();
        SetupDayPlanCacheReturns(
            new List<AttendanceDto> { new(guest.Id, guest.Name, guest.Color, AttendanceStatus.EatingIn, false) },
            new List<CommentDto> { new(guest.Id, guest.Name, guest.Color, "Hi", DateTimeOffset.UtcNow) });
        var storedDayPlan = SetupCaptureDayPlanPut();

        // Act.
        var result = await _sut.RemoveGuestFromDayAsync(Date, guest.Id);

        // Assert.
        Assert.True(result);
        _mutationQueueMock.Verify(x => x.EnqueueAsync(HouseholdId, It.Is<QueuedMutation>(y =>
            y.Method == "DELETE" && y.Url == $"days/{Date}/guests/{guest.Id}" && y.Body == null)), Times.Once);
        var stored = JsonSerializer.Deserialize<DayPlanResponse>(storedDayPlan.Value!)!;
        Assert.Equal(0, stored.GuestAttendance!.Count + stored.Comments.Count);
    }

    [Fact]
    public async Task SaveGuestChefStatusAsync_Offline_QueuesMutationAndSetsChefInCachedDayPlan()
    {
        // Arrange.
        var guest = CreateGuests()[0];
        SetupConnectivityOffline();
        SetupDayPlanCacheReturns(new List<AttendanceDto> { new(guest.Id, guest.Name, guest.Color, AttendanceStatus.EatingIn, false) });
        var storedDayPlan = SetupCaptureDayPlanPut();

        // Act.
        var result = await _sut.SaveGuestChefStatusAsync(Date, guest.Id, true);

        // Assert.
        Assert.True(result);
        _mutationQueueMock.Verify(x => x.EnqueueAsync(HouseholdId, It.Is<QueuedMutation>(y =>
            y.Method == "PUT" && y.Url == $"days/{Date}/guests/{guest.Id}/chef" && y.Body == """{"isChef":true}""")), Times.Once);
        Assert.True(JsonSerializer.Deserialize<DayPlanResponse>(storedDayPlan.Value!)!.GuestAttendance!.Single().IsChef);
    }

    [Fact]
    public async Task SaveGuestStatusAsync_Offline_QueuesMutationAndSetsStatusInCachedDayPlan()
    {
        // Arrange.
        var guest = CreateGuests()[0];
        SetupConnectivityOffline();
        SetupDayPlanCacheReturns(new List<AttendanceDto> { new(guest.Id, guest.Name, guest.Color, AttendanceStatus.EatingIn, false) });
        var storedDayPlan = SetupCaptureDayPlanPut();

        // Act.
        var result = await _sut.SaveGuestStatusAsync(Date, guest.Id, AttendanceStatus.Unknown);

        // Assert.
        Assert.True(result);
        _mutationQueueMock.Verify(x => x.EnqueueAsync(HouseholdId, It.Is<QueuedMutation>(y =>
            y.Method == "PUT" && y.Url == $"days/{Date}/guests/{guest.Id}/status" && y.Body == """{"status":0}""")), Times.Once);
        Assert.Equal(AttendanceStatus.Unknown, JsonSerializer.Deserialize<DayPlanResponse>(storedDayPlan.Value!)!.GuestAttendance!.Single().Status);
    }

    [Fact]
    public async Task GetDayPlanAsync_GuestSession_DoesNotPrePopulateSavedDishes()
    {
        // Arrange.
        SetupLocalStorageGetItem("sessionRole", "guest");
        _cacheStoreMock.Setup(x => x.GetDayPlanAsync(HouseholdId, Date)).ReturnsAsync((CachedDayPlan?)null);
        _cacheStoreMock.Setup(x => x.GetSavedDishesAsync(HouseholdId)).ReturnsAsync((CachedSavedDishes?)null);
        SetupGetDayPlan();
        var savedDishesRequest = _mockHttp
            .When(HttpMethod.Get, "http://localhost/api/saved-dishes")
            .Respond("application/json", "[]");

        // Act.
        await _sut.GetDayPlanAsync(Date);

        // Allow the fire-and-forget pre-population to run.
        await Task.Delay(200);

        // Assert.
        Assert.Equal(0, _mockHttp.GetMatchCount(savedDishesRequest));
    }

    private void SetupLocalStorageGetItem(string key, string? value)
    {
        _jsRuntimeMock
            .Setup(x => x.InvokeAsync<string?>(
                "localStorage.getItem",
                It.Is<object[]>(y => y.Length == 1 && y[0].ToString() == key)))
            .ReturnsAsync(value);
    }

    private void SetupConnectivityOnline()
    {
        _connectivityServiceMock.Setup(x => x.IsOnline).Returns(true);
    }

    private void SetupConnectivityOffline()
    {
        _connectivityServiceMock.Setup(x => x.IsOnline).Returns(false);
    }

    private void SetupGuestCacheReturnsNull()
    {
        _cacheStoreMock
            .Setup(x => x.GetGuestsAsync(HouseholdId))
            .ReturnsAsync((CachedGuests?)null);
    }

    private void SetupGuestCacheReturns(List<GuestDto> guests)
    {
        _cacheStoreMock
            .Setup(x => x.GetGuestsAsync(HouseholdId))
            .ReturnsAsync(new CachedGuests(JsonSerializer.Serialize(guests), DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()));
    }

    private void SetupDayPlanCacheReturns(List<AttendanceDto> guestAttendance, List<CommentDto>? comments = null)
    {
        var dayPlan = new DayPlanResponse(
            DateOnly.Parse(Date),
            null,
            new List<AttendanceDto>(),
            comments ?? new List<CommentDto>(),
            new List<HistoryEntryDto>(),
            guestAttendance);

        _cacheStoreMock
            .Setup(x => x.GetDayPlanAsync(HouseholdId, Date))
            .ReturnsAsync(new CachedDayPlan(Date, JsonSerializer.Serialize(dayPlan), DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()));
    }

    private StoredValue SetupCaptureDayPlanPut()
    {
        var stored = new StoredValue();
        _cacheStoreMock
            .Setup(x => x.PutDayPlanAsync(HouseholdId, Date, It.IsAny<string>()))
            .Callback<string, string, string>((_, _, json) => stored.Value = json)
            .Returns(Task.CompletedTask);

        return stored;
    }

    private void SetupGetGuests(List<GuestDto> guests)
    {
        _mockHttp
            .When(HttpMethod.Get, "http://localhost/api/guests")
            .Respond("application/json", JsonSerializer.Serialize(guests));
    }

    private void SetupGetDayPlan()
    {
        var dayPlan = new DayPlanResponse(DateOnly.Parse(Date), null, new List<AttendanceDto>(), new List<CommentDto>(), new List<HistoryEntryDto>());
        _mockHttp
            .When(HttpMethod.Get, $"http://localhost/api/days/{Date}")
            .Respond("application/json", JsonSerializer.Serialize(dayPlan));
    }

    private sealed class StoredValue
    {
        public string? Value { get; set; }
    }

    private static List<GuestDto> CreateGuests() =>
        new()
        {
            new(Guid.NewGuid(), "Alice", "#FF0000", false, 0),
            new(Guid.NewGuid(), "Bob", "#00FF00", true, 1),
        };
}
