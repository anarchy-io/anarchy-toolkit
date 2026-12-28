using Anarchy.Toolkit.Runtime.Web.Helpers.Cli.Exceptions;
using System.ComponentModel;
using System.Runtime.InteropServices;

namespace Anarchy.Toolkit.Runtime.Web.Helpers.Cli.ProcessRunners;

/// <summary>Host platform information helpers.</summary>
public static class PlatformInfoRunner
{
    /// <summary>Returns the host CPU architecture (e.g. <c>arm64</c>, <c>x86_64</c>), using <c>uname -m</c> on Unix.</summary>
    /// <remarks>
    /// On Unix the trimmed <c>uname -m</c> output is returned unchanged, so ARM64 reads <c>arm64</c> on macOS and
    /// usually <c>aarch64</c> on Linux; use <see cref="IsArmHostAsync"/> to check for ARM64. Failures to start
    /// <c>uname</c> yield an empty string; failures after it starts (e.g. a non-zero exit code) propagate through the
    /// returned task. On Windows, a cancelled token throws before reading the operating system architecture.
    /// </remarks>
    /// <param name="cancellationToken">Token to cancel the operation.</param>
    /// <returns>The architecture name, or an empty string.</returns>
    public static Task<string> GetHostCpuArchitectureAsync(CancellationToken cancellationToken = default)
    {
        if (OperatingSystem.IsWindows())
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(RuntimeInformation.OSArchitecture switch
            {
                Architecture.X64 => "x86_64",
                Architecture.Arm64 => "arm64",
                var architecture => architecture.ToString().ToLowerInvariant(),
            });
        }

        return GetUnixHostCpuArchitectureAsync("uname", cancellationToken);
    }

    internal static async Task<string> GetUnixHostCpuArchitectureAsync(
        string command,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        try
        {
            return await ProcessRunner.RunAsync(
                command,
                ["-m"],
                cancellationToken);
        }
        catch (Win32Exception)
        {
            return string.Empty;
        }
        catch (ProcessStartException)
        {
            return string.Empty;
        }
    }

    /// <summary>Determines whether the host CPU architecture is ARM64.</summary>
    /// <param name="cancellationToken">Token to cancel the operation.</param>
    /// <returns><see langword="true"/> when the host architecture is <c>arm64</c> or <c>aarch64</c>; otherwise <see langword="false"/>.</returns>
    public static async Task<bool> IsArmHostAsync(CancellationToken cancellationToken = default)
    {
        var architecture = await GetHostCpuArchitectureAsync(cancellationToken);
        return IsArm64Architecture(architecture);
    }

    internal static bool IsArm64Architecture(string architecture) => architecture is "arm64" or "aarch64";
}
