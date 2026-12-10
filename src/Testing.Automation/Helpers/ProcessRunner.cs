using System.Diagnostics;

namespace Anarchy.Toolkit.Testing.Automation.Helpers;

/// <summary>Runs a command to completion and fails with its output when it exits with a non-zero code.</summary>
public static class ProcessRunner
{
    /// <summary>Runs <paramref name="command"/> in <paramref name="directory"/> and returns its standard output.</summary>
    /// <exception cref="PresetVerificationException">The command exited with a non-zero code.</exception>
    public static async Task<string> RunAsync(string directory, string command, IEnumerable<string> arguments,
        IReadOnlyDictionary<string, string>? environment = null, CancellationToken cancellationToken = default)
    {
        var start = CreateStartInfo(directory, command, arguments, environment);
        using var process = Process.Start(start) ?? throw new PresetVerificationException($"Could not start {command}.");
        var output = process.StandardOutput.ReadToEndAsync(cancellationToken);
        var errors = process.StandardError.ReadToEndAsync(cancellationToken);
        await process.WaitForExitAsync(cancellationToken);
        if (process.ExitCode != 0)
        {
            throw new PresetVerificationException(
                $"{command} {string.Join(' ', start.ArgumentList)} exited with {process.ExitCode}: {await output}\n{await errors}");
        }

        return await output;
    }

    /// <summary>Creates a start info that redirects the output and applies the environment variables.</summary>
    public static ProcessStartInfo CreateStartInfo(string directory, string command, IEnumerable<string> arguments,
        IReadOnlyDictionary<string, string>? environment = null)
    {
        var start = new ProcessStartInfo(command) { WorkingDirectory = directory, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var argument in arguments)
        {
            start.ArgumentList.Add(argument);
        }

        foreach (var (name, value) in environment ?? new Dictionary<string, string>())
        {
            start.Environment[name] = value;
        }

        return start;
    }
}
