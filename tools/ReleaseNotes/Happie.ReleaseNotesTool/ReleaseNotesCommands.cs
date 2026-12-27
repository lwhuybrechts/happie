using System.Globalization;
using System.Text.Json;
using Happie.Shared.ReleaseNotes;

namespace Happie.ReleaseNotesTool;

/// <summary>Implements the <c>stamp</c> and <c>apply</c> commands of the release notes tool.</summary>
public static class ReleaseNotesCommands
{
    private const int Success = 0;

    private const int Failure = 1;

    private static readonly JsonSerializerOptions EntryOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = true
    };

    /// <summary>Runs the command given in the arguments.</summary>
    /// <param name="arguments">The command name followed by <c>--name value</c> pairs.</param>
    /// <param name="error">The writer that receives usage errors and validation problems.</param>
    /// <returns>The process exit code: 0 on success, 1 on any failure.</returns>
    public static int Run(string[] arguments, TextWriter error)
    {
        if (arguments.Length == 0)
        {
            error.WriteLine("Usage: stamp --file <path> --version <v> --date <yyyy-MM-dd> --entry-out <path> | apply --file <path> --entry <path>");
            return Failure;
        }

        var options = ParseOptions(arguments.Skip(1).ToArray(), error);
        if (options is null)
            return Failure;

        try
        {
            return arguments[0] switch
            {
                "stamp" => Stamp(options, error),
                "apply" => Apply(options, error),
                _ => Fail(error, $"Unknown command '{arguments[0]}'.")
            };
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            error.WriteLine(exception.Message);
            return Failure;
        }
    }

    private static int Stamp(Dictionary<string, string> options, TextWriter error)
    {
        if (!TryGetRequired(options, error, out var values, "file", "version", "date", "entry-out"))
            return Failure;

        if (!DateOnly.TryParseExact(values[2], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
            return Fail(error, $"The date '{values[2]}' is not in the format yyyy-MM-dd.");

        var file = ReleaseNotesSerializer.Deserialize(File.ReadAllText(values[0]));
        if (!IsValid(file, error))
            return Failure;

        if (file.Releases.Any(x => x.Version == values[1]))
            return Fail(error, $"Version '{values[1]}' already exists in the release notes file.");

        var result = ReleaseNotesStamper.Stamp(file, values[1], date);
        if (result.Entry is null)
            return Success;

        File.WriteAllText(values[0], ReleaseNotesSerializer.Serialize(result.File));
        File.WriteAllText(values[3], JsonSerializer.Serialize(result.Entry, EntryOptions) + "\n");
        return Success;
    }

    private static int Apply(Dictionary<string, string> options, TextWriter error)
    {
        if (!TryGetRequired(options, error, out var values, "file", "entry"))
            return Failure;

        var file = ReleaseNotesSerializer.Deserialize(File.ReadAllText(values[0]));
        if (!IsValid(file, error))
            return Failure;

        var entry = JsonSerializer.Deserialize<ReleaseNoteEntry>(File.ReadAllText(values[1]), EntryOptions);
        if (entry is null)
            return Fail(error, "The entry file is empty.");

        if (file.Releases.Any(x => x.Version == entry.Version))
            return Success;

        var applied = ReleaseNotesStamper.Apply(file, entry with { Notes = entry.Notes ?? [] });
        if (!IsValid(applied, error))
            return Failure;

        File.WriteAllText(values[0], ReleaseNotesSerializer.Serialize(applied));
        return Success;
    }

    private static bool IsValid(ReleaseNotesFile file, TextWriter error)
    {
        var problems = file.Validate();
        foreach (var problem in problems)
            error.WriteLine(problem);

        return problems.Count == 0;
    }

    private static Dictionary<string, string>? ParseOptions(string[] arguments, TextWriter error)
    {
        var options = new Dictionary<string, string>();
        for (var index = 0; index < arguments.Length; index += 2)
        {
            if (!arguments[index].StartsWith("--") || index + 1 >= arguments.Length)
            {
                error.WriteLine($"Invalid argument '{arguments[index]}'.");
                return null;
            }

            options[arguments[index][2..]] = arguments[index + 1];
        }

        return options;
    }

    private static bool TryGetRequired(Dictionary<string, string> options, TextWriter error, out string[] values, params string[] names)
    {
        values = new string[names.Length];
        for (var index = 0; index < names.Length; index++)
        {
            if (!options.TryGetValue(names[index], out var value))
            {
                error.WriteLine($"Missing required option --{names[index]}.");
                return false;
            }

            values[index] = value;
        }

        return true;
    }

    private static int Fail(TextWriter error, string message)
    {
        error.WriteLine(message);
        return Failure;
    }
}
