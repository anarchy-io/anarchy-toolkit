using Anarchy.Toolkit.Runtime.Web.Helpers.Cli.Exceptions;
using System.Diagnostics;

namespace Anarchy.Toolkit.Runtime.Web.Helpers.Cli;

/// <summary>
/// Runs external command-line processes and captures their output.
/// </summary>
public static class ProcessRunner
{
    /// <summary>
    /// Starts <paramref name="fileName"/> with the given arguments (no shell, no window), waits for it to exit and
    /// returns its trimmed standard output.
    /// </summary>
    /// <param name="fileName">The executable to run (resolved through <c>PATH</c>).</param>
    /// <param name="arguments">The arguments, passed individually without shell quoting.</param>
    /// <param name="cancellationToken">Token to cancel the process wait and output reads; cancellation stops the process tree.</param>
    /// <returns>The trimmed standard output.</returns>
    /// <exception cref="System.ComponentModel.Win32Exception">The operating system could not start the executable, e.g. it was not found or is not executable.</exception>
    /// <exception cref="ProcessStartException">Starting returned no process.</exception>
    /// <exception cref="ProcessExitCodeException">The process exited with a non-zero exit code; includes the trimmed standard error.</exception>
    public static async Task<string> RunAsync(
        string fileName,
        IEnumerable<string> arguments,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var startInfo = new ProcessStartInfo
        {
            FileName = fileName,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };

        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        using var process = Process.Start(startInfo)
                            ?? throw new ProcessStartException(fileName);

        var outputTask = process.StandardOutput.ReadToEndAsync(cancellationToken);
        var errorTask = process.StandardError.ReadToEndAsync(cancellationToken);

        try
        {
            await process.WaitForExitAsync(cancellationToken);

            var output = (await outputTask).Trim();
            var error = (await errorTask).Trim();

            if (process.ExitCode != 0)
            {
                throw new ProcessExitCodeException(fileName, process.ExitCode, error);
            }

            return output;
        }
        catch (Exception failure)
        {
            try
            {
                await StopProcessTreeAndObserveStreamsAsync(process, outputTask, errorTask);
            }
            catch (Exception cleanupFailure)
            {
                failure.Data["ProcessRunner.CleanupException"] = cleanupFailure;
            }

            throw;
        }
    }

    private static async Task StopProcessTreeAndObserveStreamsAsync(
        Process process,
        Task<string> outputTask,
        Task<string> errorTask)
    {
        try
        {
            try
            {
                process.Kill(entireProcessTree: true);
            }
            catch (InvalidOperationException)
            {
                // The process may exit between checking HasExited and killing it.
            }

            await process.WaitForExitAsync(CancellationToken.None);
        }
        finally
        {
            try
            {
                await Task.WhenAll(outputTask, errorTask);
            }
            catch
            {
                // Observe redirected-stream failures without replacing the process failure or cancellation.
            }
        }
    }
}
