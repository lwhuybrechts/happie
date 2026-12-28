using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;
using Happie.Shared.ReleaseNotes;

namespace Happie.Shared.Tests.ReleaseNotes;

public class ReleaseNotesSerializerPropertyTests
{
    // Feature: release-notes, Property 1: Serialization round trip.
    // Validates: Requirements 4.1, 4.2
    [Property(MaxTest = 100)]
    public Property Deserialize_SerializedFile_ReturnsEqualFile()
    {
        return Prop.ForAll(
            ReleaseNotesGenerators.File().ToArbitrary(),
            file =>
            {
                // Arrange.
                var json = ReleaseNotesSerializer.Serialize(file);

                // Act.
                var result = ReleaseNotesSerializer.Deserialize(json);

                // Assert.
                return AreEqual(file, result)
                    .Label($"Round trip changed the file. JSON: {json}");
            });
    }

    // Feature: whats-new, Property 1: Serialization round trip with and without details.
    // Validates: Requirements 2.1, 2.5
    [Property(MaxTest = 100)]
    public Property Deserialize_SerializedFileWithDetails_ReturnsEqualFile()
    {
        return Prop.ForAll(
            ReleaseNotesGenerators.FileWithDetails().ToArbitrary(),
            file =>
            {
                // Arrange.
                var json = ReleaseNotesSerializer.Serialize(file);

                // Act.
                var result = ReleaseNotesSerializer.Deserialize(json);

                // Assert.
                return AreEqual(file, result)
                    .Label($"Round trip changed the file. JSON: {json}");
            });
    }

    private static bool AreEqual(ReleaseNotesFile expected, ReleaseNotesFile actual) =>
        expected.Unreleased.SequenceEqual(actual.Unreleased)
        && expected.Releases.Count == actual.Releases.Count
        && expected.Releases.Zip(actual.Releases).All(x =>
            x.First.Version == x.Second.Version
            && x.First.Date == x.Second.Date
            && x.First.Notes.SequenceEqual(x.Second.Notes));
}
