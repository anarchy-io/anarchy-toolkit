using System.Net;
using System.Net.Sockets;
using System.Text.RegularExpressions;

namespace Anarchy.Toolkit.Testing.Automation.Helpers;

/// <summary>Finds free local ports and moves a generated web host onto them.</summary>
public static partial class FreePorts
{
    /// <summary>Returns a port that is free on the loopback interface.</summary>
    public static int Next()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    /// <summary>
    /// Replaces the insecure and secure ports written into a generated entry point with free ones and returns the new
    /// insecure port.
    /// </summary>
    public static async Task<int> UseInEntryPointAsync(string entryPoint, CancellationToken cancellationToken = default)
    {
        var port = Next();
        var text = await File.ReadAllTextAsync(entryPoint, cancellationToken);
        await File.WriteAllTextAsync(entryPoint, ReplacePorts(text, port, Next()), cancellationToken);
        return port;
    }

    internal static string ReplacePorts(string entryPoint, int port, int securePort)
    {
        var ports = PortsRegex().Match(entryPoint);
        if (!ports.Success)
        {
            throw new PresetVerificationException("The entry point declares no local ports.");
        }

        return entryPoint.Replace(ports.Groups[1].Value, port.ToString(), StringComparison.Ordinal)
            .Replace(ports.Groups[2].Value, securePort.ToString(), StringComparison.Ordinal);
    }

    [GeneratedRegex("(\\d{4,5}), (?:PortSecure = )?(\\d{4,5})", RegexOptions.None, 1000)]
    private static partial Regex PortsRegex();
}
