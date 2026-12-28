using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace Happie.Shared.ReleaseNotes;

/// <summary>Reads and writes the release notes data file.</summary>
public static class ReleaseNotesSerializer
{
    private static readonly JsonSerializerOptions ReadOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    private static readonly JsonSerializerOptions StringOptions = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    /// <summary>Parses the JSON content of the release notes file.</summary>
    /// <param name="json">The JSON text.</param>
    /// <returns>The parsed file. Missing lists become empty lists.</returns>
    /// <exception cref="JsonException">The JSON is malformed or empty.</exception>
    public static ReleaseNotesFile Deserialize(string json)
    {
        var file = JsonSerializer.Deserialize<ReleaseNotesFile>(json, ReadOptions)
            ?? throw new JsonException("The release notes file is empty.");

        return new ReleaseNotesFile(
            file.Unreleased ?? [],
            (file.Releases ?? [])
                .Select(x => x with { Notes = x.Notes ?? [] })
                .ToList());
    }

    /// <summary>Writes the file as indented camelCase JSON with one note per line.</summary>
    /// <param name="file">The file to write.</param>
    /// <returns>The JSON text, with LF line endings and a final newline.</returns>
    public static string Serialize(ReleaseNotesFile file)
    {
        var builder = new StringBuilder();
        builder.Append("{\n");

        builder.Append("  \"unreleased\": ");
        AppendNotes(builder, file.Unreleased, "  ");
        builder.Append(",\n");

        builder.Append("  \"releases\": ");
        if (file.Releases.Count == 0)
        {
            builder.Append("[]");
        }
        else
        {
            builder.Append("[\n");
            for (var index = 0; index < file.Releases.Count; index++)
            {
                var entry = file.Releases[index];
                builder.Append("    {\n");
                builder.Append("      \"version\": ").Append(Quote(entry.Version)).Append(",\n");
                builder.Append("      \"date\": ").Append(Quote(entry.Date)).Append(",\n");
                builder.Append("      \"notes\": ");
                AppendNotes(builder, entry.Notes, "      ");
                builder.Append('\n');
                builder.Append("    }");
                builder.Append(index < file.Releases.Count - 1 ? ",\n" : "\n");
            }

            builder.Append("  ]");
        }

        builder.Append("\n}\n");
        return builder.ToString();
    }

    private static void AppendNotes(StringBuilder builder, IReadOnlyList<LocalizedNote> notes, string indent)
    {
        if (notes.Count == 0)
        {
            builder.Append("[]");
            return;
        }

        builder.Append("[\n");
        for (var index = 0; index < notes.Count; index++)
        {
            var note = notes[index];
            builder
                .Append(indent).Append("  { \"nl\": ").Append(Quote(note.Nl))
                .Append(", \"en\": ").Append(Quote(note.En));

            if (note.HasDetails)
            {
                builder
                    .Append(", \"nlDetails\": ").Append(Quote(note.NlDetails))
                    .Append(", \"enDetails\": ").Append(Quote(note.EnDetails));
            }

            builder
                .Append(" }")
                .Append(index < notes.Count - 1 ? ",\n" : "\n");
        }

        builder.Append(indent).Append(']');
    }

    private static string Quote(string? value)
    {
        return JsonSerializer.Serialize(value, StringOptions);
    }
}
