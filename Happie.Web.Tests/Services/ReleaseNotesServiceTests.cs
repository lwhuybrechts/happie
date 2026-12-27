using System.Net;
using System.Text.Json;
using Happie.Shared.ReleaseNotes;
using Happie.Web.Services;
using RichardSzalay.MockHttp;

namespace Happie.Web.Tests.Services;

public class ReleaseNotesServiceTests
{
    private const string ReleaseNotesUrl = "http://localhost/release-notes.json";

    private readonly MockHttpMessageHandler _mockHttp = new();

    private readonly ReleaseNotesService _sut;

    public ReleaseNotesServiceTests()
    {
        var httpClient = _mockHttp.ToHttpClient();
        httpClient.BaseAddress = new Uri("http://localhost/");
        _sut = new ReleaseNotesService(httpClient);
    }

    [Fact]
    public async Task LoadAsync_ValidFile_ReturnsParsedReleaseNotes()
    {
        // Arrange.
        var releaseNotes = CreateReleaseNotesFile();
        SetupReleaseNotesResponse(ReleaseNotesSerializer.Serialize(releaseNotes));

        // Act.
        var result = await _sut.LoadAsync();

        // Assert.
        // Records with lists compare by reference, so compare the serialized form.
        Assert.Equal(ReleaseNotesSerializer.Serialize(releaseNotes), ReleaseNotesSerializer.Serialize(result));
    }

    [Fact]
    public async Task LoadAsync_HttpFailure_ThrowsHttpRequestException()
    {
        // Arrange.
        SetupFailureResponse();

        // Act.
        var act = () => _sut.LoadAsync();

        // Assert.
        await Assert.ThrowsAsync<HttpRequestException>(act);
    }

    [Fact]
    public async Task LoadAsync_MalformedJson_ThrowsJsonException()
    {
        // Arrange.
        SetupReleaseNotesResponse("{ this is not json");

        // Act.
        var act = () => _sut.LoadAsync();

        // Assert.
        await Assert.ThrowsAnyAsync<JsonException>(act);
    }

    [Fact]
    public async Task LoadAsync_RetryAfterFailure_ReturnsParsedReleaseNotes()
    {
        // Arrange.
        var releaseNotes = CreateReleaseNotesFile();
        SetupFailureResponse();
        SetupReleaseNotesResponse(ReleaseNotesSerializer.Serialize(releaseNotes));
        await Assert.ThrowsAsync<HttpRequestException>(() => _sut.LoadAsync());

        // Act.
        var result = await _sut.LoadAsync();

        // Assert.
        // Records with lists compare by reference, so compare the serialized form.
        Assert.Equal(ReleaseNotesSerializer.Serialize(releaseNotes), ReleaseNotesSerializer.Serialize(result));
    }

    [Fact]
    public async Task LoadAsync_CalledAgainAfterSuccess_DoesNotRequestAgain()
    {
        // Arrange.
        var request = SetupReleaseNotesResponse(ReleaseNotesSerializer.Serialize(CreateReleaseNotesFile()));
        await _sut.LoadAsync();

        // Act.
        await _sut.LoadAsync();

        // Assert.
        Assert.Equal(1, _mockHttp.GetMatchCount(request));
    }

    private MockedRequest SetupReleaseNotesResponse(string json)
    {
        return _mockHttp
            .Expect(ReleaseNotesUrl)
            .Respond("application/json", json);
    }

    private void SetupFailureResponse()
    {
        _mockHttp
            .Expect(ReleaseNotesUrl)
            .Respond(HttpStatusCode.InternalServerError);
    }

    private static ReleaseNotesFile CreateReleaseNotesFile() =>
        new(
            new List<LocalizedNote> { new("Nieuw", "New") },
            new List<ReleaseNoteEntry>
            {
                new("1.0.2", "2026-01-05", new List<LocalizedNote> { new("Donkere modus", "Dark mode") }),
            });
}
