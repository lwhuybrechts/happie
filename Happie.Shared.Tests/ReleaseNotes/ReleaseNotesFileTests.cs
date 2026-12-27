using Happie.Shared.ReleaseNotes;

namespace Happie.Shared.Tests.ReleaseNotes;

public class ReleaseNotesFileTests
{
    [Fact]
    public void Validate_ShippedReleaseNotesFile_ReportsNoProblems()
    {
        // Arrange.
        var json = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "release-notes.json"));
        var file = ReleaseNotesSerializer.Deserialize(json);

        // Act.
        var problems = file.Validate();

        // Assert.
        Assert.Empty(problems);
    }

    [Fact]
    public void Serialize_ShippedReleaseNotesFile_ReproducesTheFileExactly()
    {
        // Arrange.
        var json = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "release-notes.json"));

        // Act.
        var result = ReleaseNotesSerializer.Serialize(ReleaseNotesSerializer.Deserialize(json));

        // Assert.
        Assert.Equal(json.Replace("\r\n", "\n"), result.Replace("\r\n", "\n"));
    }
}