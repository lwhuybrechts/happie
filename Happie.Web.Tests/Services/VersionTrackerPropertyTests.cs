using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;
using System.Net;
using Happie.Shared.Contracts;
using Happie.Web.Services;
using Happie.Web.Tests.Helpers;
using Microsoft.Extensions.Configuration;
using Moq;

namespace Happie.Web.Tests.Services;

// Feature: version-tracking, Property 5: At-most-once reporting per app lifecycle.
public class VersionTrackerPropertyTests
{
    private static readonly Arbitrary<int> CallCountArb =
        Gen.Choose(1, 10).ToArbitrary();

    private static readonly Arbitrary<(string? PreviousVersion, int CallCount)> ReportArb =
        Gen.Choose(1, 10)
            .SelectMany(callCount => Gen.OneOf(
                    Gen.Constant<string?>(null),
                    Gen.Choose(0, 99).SelectMany(major => Gen.Choose(0, 999).Select(build => (string?)$"{major}.0.{build}")))
                .Select(previousVersion => (previousVersion, callCount)))
            .ToArbitrary();

    // Feature: whats-new, Property 11: The previous version of an OK response is returned unchanged, whatever the number of calls.
    [Property(MaxTest = 100)]
    public Property GetPreviousVersionAsync_OkResponse_ReturnsReportedPreviousVersion()
    {
        return Prop.ForAll(
            ReportArb,
            async input =>
            {
                // Arrange.
                var handler = new MockHttpMessageHandler(HttpStatusCode.OK, new ReportVersionResponse(input.PreviousVersion));
                var httpClient = new HttpClient(handler)
                {
                    BaseAddress = new Uri("http://localhost/api/")
                };
                var connectivityMock = new Mock<IConnectivityService>();
                connectivityMock.Setup(x => x.IsOnline).Returns(true);
                var configuration = new ConfigurationBuilder()
                    .AddInMemoryCollection(new Dictionary<string, string?> { ["AppVersion"] = "2.1.0.42" })
                    .Build();
                var sut = new VersionTracker(httpClient, connectivityMock.Object, configuration);

                // Act.
                for (var i = 0; i < input.CallCount; i++)
                    sut.ReportVersionAsync();

                var result = await sut.GetPreviousVersionAsync();

                // Assert.
                return (result == input.PreviousVersion)
                    .Label($"Expected '{input.PreviousVersion}' but got '{result}'");
            });
    }

    // Feature: version-tracking, Property 5: At-most-once reporting per app lifecycle.
    [Property(MaxTest = 100)]
    public Property ReportVersionAsync_MultipleInvocations_InitiatesAtMostOneHttpRequest()
    {
        return Prop.ForAll(
            CallCountArb,
            async callCount =>
            {
                // Arrange.
                var handler = new CountingHttpMessageHandler();
                var httpClient = new HttpClient(handler)
                {
                    BaseAddress = new Uri("http://localhost/api/")
                };
                var connectivityMock = new Mock<IConnectivityService>();
                connectivityMock.Setup(x => x.IsOnline).Returns(true);
                var configuration = new ConfigurationBuilder()
                    .AddInMemoryCollection(new Dictionary<string, string?> { ["AppVersion"] = "2.1.0.42" })
                    .Build();
                var sut = new VersionTracker(httpClient, connectivityMock.Object, configuration);

                // Act.
                for (var i = 0; i < callCount; i++)
                    sut.ReportVersionAsync();

                // Allow the fire-and-forget task to complete.
                await Task.Delay(100);

                // Assert.
                return (handler.CallCount <= 1)
                    .Label($"Expected at most 1 HTTP request but got {handler.CallCount} after {callCount} invocations");
            });
    }
}
