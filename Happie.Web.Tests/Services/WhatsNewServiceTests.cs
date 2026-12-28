using System.Net;
using Happie.Shared.ReleaseNotes;
using Happie.Web.Services;
using Happie.Web.Tests.Helpers;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.JSInterop;
using RichardSzalay.MockHttp;

namespace Happie.Web.Tests.Services;

public class WhatsNewServiceTests
{
    private const string ReleaseNotesUrl = "http://localhost/release-notes.json";
    private const string CurrentVersion = "1.0.5";

    private readonly RichardSzalay.MockHttp.MockHttpMessageHandler _mockHttp = new();

    [Fact]
    public async Task CheckAsync_NoPreviousVersion_ReturnsNull()
    {
        // Arrange.
        SetupReleaseNotesResponse();
        var sut = CreateSut(CreateTracker(null));

        // Act.
        var result = await sut.CheckAsync();

        // Assert.
        Assert.Null(result);
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("")]
    [InlineData("1.x.3")]
    public async Task CheckAsync_InvalidPreviousVersion_ReturnsNull(string previousVersion)
    {
        // Arrange.
        SetupReleaseNotesResponse();
        var sut = CreateSut(CreateTracker(previousVersion));

        // Act.
        var result = await sut.CheckAsync();

        // Assert.
        Assert.Null(result);
    }

    [Fact]
    public async Task CheckAsync_PreviousVersionEqualToCurrent_ReturnsNull()
    {
        // Arrange.
        SetupReleaseNotesResponse();
        var sut = CreateSut(CreateTracker(CurrentVersion));

        // Act.
        var result = await sut.CheckAsync();

        // Assert.
        Assert.Null(result);
    }

    [Fact]
    public async Task CheckAsync_PreviousVersionHigherThanCurrent_ReturnsNull()
    {
        // Arrange.
        SetupReleaseNotesResponse();
        var sut = CreateSut(CreateTracker("1.0.9"));

        // Act.
        var result = await sut.CheckAsync();

        // Assert.
        Assert.Null(result);
    }

    [Fact]
    public async Task CheckAsync_PreviousVersionLowerWithEntries_ReturnsPreviousVersion()
    {
        // Arrange.
        SetupReleaseNotesResponse();
        var sut = CreateSut(CreateTracker("1.0.2"));

        // Act.
        var result = await sut.CheckAsync();

        // Assert.
        Assert.Equal("1.0.2", result);
    }

    [Fact]
    public async Task CheckAsync_PreviousVersionLowerWithoutEntries_ReturnsNull()
    {
        // Arrange.
        SetupReleaseNotesResponse();
        var sut = CreateSut(CreateTracker("1.0.3"), appVersion: "1.0.4");

        // Act.
        var result = await sut.CheckAsync();

        // Assert.
        Assert.Null(result);
    }

    [Fact]
    public async Task CheckAsync_LoadFails_ReturnsNull()
    {
        // Arrange.
        _mockHttp.Expect(ReleaseNotesUrl).Respond(HttpStatusCode.InternalServerError);
        var sut = CreateSut(CreateTracker("1.0.2"));

        // Act.
        var result = await sut.CheckAsync();

        // Assert.
        Assert.Null(result);
    }

    [Fact]
    public async Task CheckAsync_SecondCall_ReturnsNullAndDoesNotCheckAgain()
    {
        // Arrange.
        SetupReleaseNotesResponse();
        var tracker = CreateTracker("1.0.2");
        var sut = CreateSut(tracker);
        await sut.CheckAsync();

        // Act.
        var result = await sut.CheckAsync();

        // Assert.
        Assert.Null(result);
        Assert.Equal(1, tracker.CallCount);
    }

    [Fact]
    public async Task CheckAsync_TrackerFinishesLate_WaitsAndReturnsPreviousVersion()
    {
        // Arrange.
        SetupReleaseNotesResponse();
        var taskCompletionSource = new TaskCompletionSource<string?>();
        var sut = CreateSut(new FakeVersionTracker(taskCompletionSource.Task));

        // Act.
        var checkTask = sut.CheckAsync();
        var completedEarly = checkTask.IsCompleted;
        taskCompletionSource.SetResult("1.0.2");
        var result = await checkTask;

        // Assert.
        Assert.False(completedEarly);
        Assert.Equal("1.0.2", result);
    }

    [Fact]
    public void Constructor_Parameters_HaveNoJsRuntime()
    {
        // Arrange.
        var parameterTypes = typeof(WhatsNewService)
            .GetConstructors()
            .SelectMany(x => x.GetParameters())
            .Select(x => x.ParameterType);

        // Act.
        var usesJsRuntime = parameterTypes.Any(x => x == typeof(IJSRuntime));

        // Assert.
        Assert.False(usesJsRuntime);
    }

    private void SetupReleaseNotesResponse()
    {
        var json = ReleaseNotesSerializer.Serialize(CreateReleaseNotesFile());
        _mockHttp
            .When(ReleaseNotesUrl)
            .Respond("application/json", json);
    }

    private WhatsNewService CreateSut(FakeVersionTracker tracker, string appVersion = CurrentVersion)
    {
        var httpClient = _mockHttp.ToHttpClient();
        httpClient.BaseAddress = new Uri("http://localhost/");
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["AppVersion"] = appVersion })
            .Build();

        return new WhatsNewService(
            tracker,
            new ReleaseNotesService(httpClient),
            configuration,
            NullLogger<WhatsNewService>.Instance);
    }

    private static FakeVersionTracker CreateTracker(string? previousVersion) =>
        new(Task.FromResult(previousVersion));

    private static ReleaseNotesFile CreateReleaseNotesFile() =>
        new(
            new List<LocalizedNote>(),
            new List<ReleaseNoteEntry>
            {
                new("1.0.5", "2026-01-05", new List<LocalizedNote> { new("Vijf", "Five") }),
                new("1.0.3", "2026-01-03", new List<LocalizedNote> { new("Drie", "Three") }),
                new("1.0.1", "2026-01-01", new List<LocalizedNote> { new("Een", "One") }),
            });
}
