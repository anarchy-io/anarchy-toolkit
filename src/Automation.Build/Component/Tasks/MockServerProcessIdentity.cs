using System.Diagnostics;
using System.Globalization;

namespace Anarchy.Toolkit.Automation.Build.Component.Tasks;

/// <summary>
/// What tells a background mock server apart from a later process with the same ID. Every value is the same whichever
/// process reads it, so identities are compared exactly.
/// </summary>
/// <param name="StartUtcTicks">The start time on Windows and macOS; <see langword="null"/> on Linux.</param>
/// <param name="LinuxStartTicks">The kernel's start time on Linux, in clock ticks since boot.</param>
/// <param name="LinuxBootId">The boot <paramref name="LinuxStartTicks"/> counts from.</param>
internal sealed record MockServerProcessIdentity(long? StartUtcTicks, ulong? LinuxStartTicks, string? LinuxBootId)
{
    // Field 22 of /proc/<pid>/stat, counted from field 3: the first one after the command name.
    private const int StartTicksIndex = 22 - 3;

    /// <summary>Reads the identity of <paramref name="process"/>.</summary>
    /// <param name="process">The process.</param>
    /// <returns>The identity, or <see langword="null"/> when the process is gone or cannot be inspected.</returns>
    internal static MockServerProcessIdentity? TryCapture(Process process)
    {
        if (!OperatingSystem.IsLinux())
        {
            return new MockServerProcessIdentity(process.StartTime.ToUniversalTime().Ticks, null, null);
        }

        // Process.StartTime adds a boot time that each .NET process estimates for itself, so it differs between builds.
        try
        {
            var stat = File.ReadAllText(string.Create(CultureInfo.InvariantCulture, $"/proc/{process.Id}/stat"));
            var bootId = File.ReadAllText("/proc/sys/kernel/random/boot_id").Trim();
            return ParseLinuxStartTicks(stat) is { } startTicks && Guid.TryParseExact(bootId, "D", out _)
                ? new MockServerProcessIdentity(null, startTicks, bootId)
                : null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>Reads the start time from the content of <c>/proc/&lt;pid&gt;/stat</c>.</summary>
    /// <param name="stat">The content.</param>
    /// <returns>The clock ticks since boot, or <see langword="null"/> when the content is not valid.</returns>
    internal static ulong? ParseLinuxStartTicks(string stat)
    {
        // The command name is in parentheses and can itself contain spaces and parentheses.
        var nameEnd = stat.LastIndexOf(')');
        if (nameEnd < 0)
        {
            return null;
        }

        var fields = stat[(nameEnd + 1)..].Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        return fields.Length > StartTicksIndex
            && ulong.TryParse(fields[StartTicksIndex], NumberStyles.None, CultureInfo.InvariantCulture, out var ticks)
                ? ticks
                : null;
    }

}
