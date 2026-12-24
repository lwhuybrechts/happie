using System.Net;
using System.Net.Sockets;

namespace Happie.E2ETests.Infrastructure;

/// <summary>Checks and waits for local TCP ports.</summary>
public static class PortProbe
{
    /// <summary>Returns whether something accepts connections on the local port.</summary>
    public static async Task<bool> IsOpenAsync(int port)
    {
        try
        {
            using var client = new TcpClient();
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(1));
            // IPv4 loopback on purpose: on Windows a refused connection to ::1 takes about two seconds, longer than the timeout.
            await client.ConnectAsync(IPAddress.Loopback, port, timeout.Token);
            return true;
        }
        catch (Exception exception) when (exception is SocketException or OperationCanceledException)
        {
            return false;
        }
    }

    /// <summary>Waits until the local port accepts connections, or throws with the process output when it does not in time.</summary>
    public static async Task WaitUntilOpenAsync(int port, TimeSpan timeout, ManagedProcess? process)
    {
        var deadline = DateTime.UtcNow + timeout;

        while (DateTime.UtcNow < deadline)
        {
            if (await IsOpenAsync(port))
                return;

            await Task.Delay(500);
        }

        throw new TimeoutException($"Port {port} did not open within {timeout.TotalSeconds:0} seconds.{Environment.NewLine}{process?.RecentOutput}");
    }
}
