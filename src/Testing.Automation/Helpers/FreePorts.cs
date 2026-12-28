using System.Net;
using System.Net.Sockets;
using System.Text.RegularExpressions;

namespace Anarchy.Toolkit.Testing.Automation.Helpers;

/// <summary>Finds free local ports and moves a generated web host onto them.</summary>
public static partial class FreePorts
{
    private const int RememberedPorts = 256;
    private static readonly Lock Gate = new();
    private static readonly Queue<int> Recent = new();

    /// <summary>
    /// Returns a port that is free on the loopback interface and was not among the last ones returned in this process.
    /// </summary>
    /// <remarks>The port is not reserved: another process can take it before it is bound.</remarks>
    public static int Next()
    {
        lock (Gate)
        {
            // Rejected ports stay bound until one is accepted, so the operating system cannot offer them again.
            var held = new List<TcpListener>();
            try
            {
                while (true)
                {
                    var listener = new TcpListener(IPAddress.Loopback, 0);
                    held.Add(listener);
                    listener.Start();
                    var port = ((IPEndPoint)listener.LocalEndpoint).Port;
                    if (Recent.Contains(port))
                    {
                        continue;
                    }

                    Recent.Enqueue(port);
                    if (Recent.Count > RememberedPorts)
                    {
                        Recent.Dequeue();
                    }

                    return port;
                }
            }
            finally
            {
                held.ForEach(listener => listener.Dispose());
            }
        }
    }

    internal static bool IsFree(int port)
    {
        try
        {
            using var listener = new TcpListener(IPAddress.Loopback, port);
            listener.Start();
            return true;
        }
        catch (SocketException exception) when (exception.SocketErrorCode == SocketError.AddressAlreadyInUse)
        {
            return false;
        }
    }

    /// <summary>
    /// Replaces the insecure and secure ports written into a generated entry point with free ones and returns the new
    /// insecure port.
    /// </summary>
    /// <exception cref="PresetVerificationException">The entry point has no unambiguous supported port pair.</exception>
    public static async Task<int> UseInEntryPointAsync(string entryPoint, CancellationToken cancellationToken = default)
    {
        var port = Next();
        var text = await File.ReadAllTextAsync(entryPoint, cancellationToken);
        await File.WriteAllTextAsync(entryPoint, ReplacePorts(text, port, Next()), cancellationToken);
        return port;
    }

    internal static string ReplacePorts(string entryPoint, int port, int securePort)
    {
        // Preserve offsets into the original source. Comments can separate tokens; literals cannot.
        var code = NonCodeRegex().Replace(entryPoint, match => new string(match.ValueSpan[0] == '/' ? ' ' : '#', match.Length));
        var ports = PortsRegex().Match(code);
        if (!ports.Success || !ports.Groups["http"].Success || ports.NextMatch().Success ||
            code.AsSpan(0, ports.Index).TrimEnd().EndsWith(".", StringComparison.Ordinal))
        {
            throw new PresetVerificationException("Expected one generated local port pair in Run, RunWebHost or LocalPorts.");
        }

        var http = ports.Groups["http"];
        var https = ports.Groups["https"];
        return $"{entryPoint[..http.Index]}{port}{entryPoint[(http.Index + http.Length)..https.Index]}{securePort}{entryPoint[(https.Index + https.Length)..]}";
    }

    [GeneratedRegex(""""
        //[^\r\n]* | /\* .*? \*/ | '(?:\\.|[^'\\])+' |
        (?<quotes>"{3,}) .*? \k<quotes> | @\$?"(?:""|[^"])*" | "(?:\\.|[^"\\])*"
        """", RegexOptions.IgnorePatternWhitespace | RegexOptions.Singleline, 1000)]
    private static partial Regex NonCodeRegex();

    // Match the call prefix even for unsupported arguments so a second declaration cannot be silently ignored.
    [GeneratedRegex("""
        \b(?:WebAppEntryPoint\s*\.\s*|(?<!\.))Run(?:WebHost)?\s*(?:<\s*[\w.]+\s*>)?\s*\(\s*args\s*,\s*
        (?:
            (?<http>[0-9]+)\s*,\s*(?<https>[0-9]+)\s*\)
          | new\s+WebHostOptions\s*(?:\(\s*\))?\s*\{\s*PortInsecure\s*=\s*(?<http>[0-9]+)\s*,\s*
            PortSecure\s*=\s*(?<https>[0-9]+)\s*,?\s*\}\s*(?=[,)])
        )?
        | \bnew\s+LocalPorts\s*\(\s*(?:(?<http>[0-9]+)\s*,\s*(?:PortSecure\s*=\s*)?(?<https>[0-9]+)\s*\))?
        """, RegexOptions.IgnorePatternWhitespace, 1000)]
    private static partial Regex PortsRegex();
}
