using Bunit;
using Happie.Shared.ReleaseNotes;
using Happie.Web.Services;
using Microsoft.Extensions.DependencyInjection;
using Moq;

namespace Happie.Web.Tests.Helpers;

/// <summary>Registers a mocked <see cref="ReleaseNotesService"/>, so components that show the release notes do not fetch a file.</summary>
public static class ReleaseNotesServiceExtensions
{
    /// <summary>Registers a service that returns the given file, or an empty file when none is given.</summary>
    public static void RegisterReleaseNotesService(this BunitContext context, ReleaseNotesFile? releaseNotes = null)
    {
        var file = releaseNotes ?? new ReleaseNotesFile([], []);
        context.RegisterReleaseNotesService(() => Task.FromResult(file));
    }

    /// <summary>Registers a service whose load call runs the given function, so tests can delay or fail the load.</summary>
    public static void RegisterReleaseNotesService(this BunitContext context, Func<Task<ReleaseNotesFile>> load)
    {
        var serviceMock = new Mock<ReleaseNotesService>(new HttpClient());
        serviceMock
            .Setup(x => x.LoadAsync(It.IsAny<CancellationToken>()))
            .Returns(load);
        context.Services.AddSingleton(serviceMock.Object);
    }
}
