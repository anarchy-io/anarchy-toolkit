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
        cancellationToken.ThrowIfCancellationRequested();
        var start = CreateStartInfo(directory, command, arguments, environment);
        using var streamsLifetime = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        using var process = Process.Start(start) ?? throw new PresetVerificationException($"Could not start {command}.");
        var output = process.StandardOutput.ReadToEndAsync(streamsLifetime.Token);
        var errors = process.StandardError.ReadToEndAsync(streamsLifetime.Token);
        string[] streams;
        try
        {
            await process.WaitForExitAsync(cancellationToken);
            streams = await Task.WhenAll(output, errors);
        }
        catch (Exception failure)
        {
            try
            {
                await StopProcessTreeAndObserveStreamsAsync(process, output, errors, streamsLifetime);
            }
            catch (Exception cleanupFailure)
            {
                failure.Data["ProcessRunner.CleanupException"] = cleanupFailure;
            }

            throw;
        }

        if (process.ExitCode != 0)
        {
            throw new PresetVerificationException(
                $"{command} {string.Join(' ', start.ArgumentList)} exited with {process.ExitCode}: {streams[0]}\n{streams[1]}");
        }

        return streams[0];
    }

    internal static async Task<(string Output, string Errors)> StopProcessTreeAndObserveStreamsAsync(
        Process process,
        Task<string> outputTask,
        Task<string> errorTask,
        CancellationTokenSource streamsLifetime)
    {
        string output;
        string errors;
        try
        {
            try
            {
                if (!process.HasExited)
                {
                    process.Kill(entireProcessTree: true);
                }
            }
            catch (InvalidOperationException) when (process.HasExited)
            {
                // The process may exit between checking HasExited and killing it.
            }

            await process.WaitForExitAsync(CancellationToken.None);
        }
        finally
        {
            // Usually EOF follows process exit immediately; bound the drain if another process still holds a pipe.
            streamsLifetime.CancelAfter(TimeSpan.FromSeconds(1));
            output = await ObserveAsync(outputTask);
            errors = await ObserveAsync(errorTask);
        }

        return (output, errors);

        static async Task<string> ObserveAsync(Task<string> stream)
        {
            try
            {
                return await stream;
            }
            catch
            {
                return string.Empty;
            }
        }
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
