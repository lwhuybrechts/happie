using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;

namespace Happie.Api.IntegrationTests.Infrastructure;

/// <summary>
/// The storage of the integration test run. The first use starts a private Azurite with an empty data folder on test ports,
/// so the tests never empty the local database a developer works with. The Azurite stops when the test process exits.
/// Setting AZURE_STORAGE_CONNECTION_STRING uses that storage instead.
/// </summary>
public static class IntegrationStorage
{
    private const int BlobPort = 10200;
    private const int QueuePort = 10201;
    private const int TablePort = 10202;
    private const int MaximumOutputLines = 40;

    // The account name and key are the public, fixed emulator account, not a secret; only the ports differ from UseDevelopmentStorage=true.
    private const string EmulatorConnectionString =
        "DefaultEndpointsProtocol=http;AccountName=devstoreaccount1;" +
        "AccountKey=Eby8vdM02xNOcqFlqUwJPLlmEtlCDXJ1OUzFT50uSRZ6IFsuFq2UVErCz4I6tq/K1SZFPTOtr/KBHBeksoGMGw==;" +
        "BlobEndpoint=http://127.0.0.1:10200/devstoreaccount1;" +
        "QueueEndpoint=http://127.0.0.1:10201/devstoreaccount1;" +
        "TableEndpoint=http://127.0.0.1:10202/devstoreaccount1;";

    private static readonly TimeSpan StartTimeout = TimeSpan.FromSeconds(30);
    private static readonly Lazy<string> s_connectionString = new(Start);
    private static readonly ConcurrentQueue<string> s_outputLines = new();

    /// <summary>The connection string every integration test uses. Starts the Azurite of the test run on first use.</summary>
    public static string ConnectionString => s_connectionString.Value;

    private static string Start()
    {
        var configured = Environment.GetEnvironmentVariable("AZURE_STORAGE_CONNECTION_STRING");
        if (!string.IsNullOrEmpty(configured))
            return configured;

        if (IsPortOpen(TablePort))
        {
            throw new InvalidOperationException(
                $"Port {TablePort} is already in use. The integration tests start their own Azurite on ports {BlobPort}-{TablePort}. " +
                "A test run that was stopped halfway may have left one running: stop the process that listens on that port and run the tests again.");
        }

        var dataPath = Path.Combine(AppContext.BaseDirectory, "azurite");
        if (Directory.Exists(dataPath))
            Directory.Delete(dataPath, recursive: true);

        Directory.CreateDirectory(dataPath);

        var process = StartAzurite(dataPath);
        AppDomain.CurrentDomain.ProcessExit += (_, _) => Stop(process);
        WaitUntilListening(process);
        return EmulatorConnectionString;
    }

    private static Process StartAzurite(string dataPath)
    {
        var arguments = $"--silent --location \"{dataPath}\" --blobPort {BlobPort} --queuePort {QueuePort} --tablePort {TablePort}";

        // On Windows the command runs through cmd.exe so that the azurite npm shim resolves.
        var startInfo = new ProcessStartInfo
        {
            FileName = OperatingSystem.IsWindows() ? "cmd.exe" : "azurite",
            Arguments = OperatingSystem.IsWindows() ? $"/c azurite {arguments}" : arguments,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };

        var process = new Process { StartInfo = startInfo };
        process.OutputDataReceived += (_, eventArgs) => Record(eventArgs.Data);
        process.ErrorDataReceived += (_, eventArgs) => Record(eventArgs.Data);
        process.Start();
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        return process;
    }

    private static void WaitUntilListening(Process process)
    {
        var deadline = DateTime.UtcNow + StartTimeout;

        while (DateTime.UtcNow < deadline)
        {
            if (IsPortOpen(TablePort))
                return;

            Thread.Sleep(200);
        }

        Stop(process);
        throw new TimeoutException(
            $"Azurite did not open port {TablePort} within {StartTimeout.TotalSeconds:0} seconds. Is Azurite installed (npm install -g azurite)?" +
            $"{Environment.NewLine}{string.Join(Environment.NewLine, s_outputLines)}");
    }

    private static bool IsPortOpen(int port)
    {
        try
        {
            using var client = new TcpClient();

            // IPv4 loopback on purpose: on Windows a refused connection to ::1 takes about two seconds.
            return client.ConnectAsync(IPAddress.Loopback, port).Wait(TimeSpan.FromSeconds(1)) && client.Connected;
        }
        catch (AggregateException exception) when (exception.InnerException is SocketException)
        {
            return false;
        }
    }

    private static void Stop(Process process)
    {
        try
        {
            if (!process.HasExited)
                process.Kill(entireProcessTree: true);
        }
        catch (InvalidOperationException)
        {
            // The process already exited.
        }
    }

    private static void Record(string? line)
    {
        if (line is null)
            return;

        s_outputLines.Enqueue(line);

        while (s_outputLines.Count > MaximumOutputLines)
            s_outputLines.TryDequeue(out _);
    }
}
