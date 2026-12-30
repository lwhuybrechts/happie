using System.Collections.Concurrent;
using System.Diagnostics;

namespace Happie.E2ETests.Infrastructure;

/// <summary>A child process started by the test run that is stopped together with its child processes on dispose.</summary>
public sealed class ManagedProcess : IDisposable
{
    private const int MaximumOutputLines = 40;

    private readonly Process _process;
    private readonly ConcurrentQueue<string> _outputLines = new();

    private ManagedProcess(Process process)
    {
        _process = process;
    }

    /// <summary>The most recent output lines of the process, used to explain a failed startup.</summary>
    public string RecentOutput => string.Join(Environment.NewLine, _outputLines);

    /// <summary>Starts a command line tool. On Windows the command runs through cmd.exe so that npm shims such as azurite resolve.</summary>
    public static ManagedProcess Start(string command, string arguments, string workingDirectory, IReadOnlyDictionary<string, string>? environment = null)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = OperatingSystem.IsWindows() ? "cmd.exe" : command,
            Arguments = OperatingSystem.IsWindows() ? $"/c {command} {arguments}" : arguments,
            WorkingDirectory = workingDirectory,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };

        if (environment is not null)
        {
            foreach (var pair in environment)
                startInfo.Environment[pair.Key] = pair.Value;
        }

        var process = new Process { StartInfo = startInfo };
        var managedProcess = new ManagedProcess(process);
        process.OutputDataReceived += (_, eventArgs) => managedProcess.Record(eventArgs.Data);
        process.ErrorDataReceived += (_, eventArgs) => managedProcess.Record(eventArgs.Data);
        process.Start();
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        return managedProcess;
    }

    /// <summary>
    /// Waits until the process exits and returns its exit code. Throws a <see cref="TimeoutException"/> when it runs longer than the timeout.
    /// Checks <see cref="Process.HasExited"/> instead of <see cref="Process.WaitForExitAsync(CancellationToken)"/>, which also waits until the
    /// redirected output closes: build servers that dotnet build leaves running keep that output open.
    /// </summary>
    public async Task<int> WaitForExitAsync(TimeSpan timeout)
    {
        var deadline = DateTime.UtcNow + timeout;

        while (!_process.HasExited)
        {
            if (DateTime.UtcNow >= deadline)
                throw new TimeoutException($"The process did not exit within {timeout.TotalSeconds:0} seconds.{Environment.NewLine}{RecentOutput}");

            await Task.Delay(200);
        }

        return _process.ExitCode;
    }

    public void Dispose()
    {
        try
        {
            if (!_process.HasExited)
                _process.Kill(entireProcessTree: true);
        }
        catch (InvalidOperationException)
        {
            // The process already exited.
        }

        _process.Dispose();
    }

    private void Record(string? line)
    {
        if (line is null)
            return;

        _outputLines.Enqueue(line);

        while (_outputLines.Count > MaximumOutputLines)
            _outputLines.TryDequeue(out _);
    }
}
