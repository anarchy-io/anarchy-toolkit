using Anarchy.Toolkit.Automation.Helpers.Files;
using Fallout.Common.IO;
using System.ComponentModel;
using System.Diagnostics;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Anarchy.Toolkit.Automation.Build.Component.Tasks;

/// <summary>
/// A mock server started in the background by <see cref="MockServerTasks.Start"/>, as saved to its state file.
/// </summary>
/// <param name="ProcessId">The process to stop.</param>
/// <param name="Port">The port it listens on.</param>
/// <param name="Url">Its base address.</param>
/// <param name="LogFile">The file its output goes to.</param>
public sealed record MockServerState(int ProcessId, int Port, string Url, string LogFile);

/// <summary>
/// Starts and stops an <c>Anarchy.Toolkit.Runtime.Web.MockServer</c> host (a project running <c>MockServerEntryPoint</c>) in
/// the background, so it outlives the build that started it until <see cref="Stop"/>.
/// </summary>
/// <remarks>Used by <see cref="IMockServerBuild"/>.</remarks>
public static partial class MockServerTasks
{
    /// <summary>The prefix of the line the mock server prints once it listens.</summary>
    public const string ReadyPrefix = "MOCKSERVER_READY";

    /// <summary>
    /// The mock server's command-line arguments.
    /// </summary>
    /// <param name="port">The port, or <see langword="null"/> for its default.</param>
    /// <param name="expectations">Expectation files, directories or globs.</param>
    /// <param name="recordFile">The record file, or <see langword="null"/>.</param>
    /// <param name="verbosity">The verbosity, or <see langword="null"/> for its default.</param>
    /// <param name="extra">Extra arguments, split on spaces.</param>
    /// <param name="ui">Whether hosts with a UI serve it; <see langword="false"/> passes <c>--no-ui</c>.</param>
    /// <returns>The arguments.</returns>
    public static IReadOnlyList<string> Arguments(
        int? port, IEnumerable<string> expectations, string? recordFile, string? verbosity, string? extra, bool ui = true)
    {
        var args = new List<string>();
        if (port is { } p)
        {
            args.AddRange(["--port", p.ToString()]);
        }

        foreach (var expectation in expectations)
        {
            args.AddRange(["--expectations", expectation]);
        }

        if (!string.IsNullOrWhiteSpace(recordFile))
        {
            args.AddRange(["--record", recordFile]);
        }

        if (!string.IsNullOrWhiteSpace(verbosity))
        {
            args.AddRange(["--verbosity", verbosity]);
        }

        if (!ui)
        {
            args.Add("--no-ui");
        }

        if (!string.IsNullOrWhiteSpace(extra))
        {
            args.AddRange(extra.Split(' ', StringSplitOptions.RemoveEmptyEntries));
        }

        return args;
    }

    /// <summary>Reads the port and URL from a ready line.</summary>
    /// <param name="line">An output line.</param>
    /// <returns>The port and URL, or <see langword="null"/> when it is not the ready line.</returns>
    public static (int Port, string Url)? ParseReady(string line) =>
        ReadyLine().Match(line) is { Success: true } match ? (int.Parse(match.Groups["port"].Value), match.Groups["url"].Value) : null;

    /// <summary>
    /// Runs <paramref name="project"/> with <c>dotnet run --no-build</c> in the background, its output going to
    /// <paramref name="logFile"/>, waits for its ready line and saves its state to <paramref name="stateFile"/>.
    /// </summary>
    /// <param name="project">The mock server host project, already built in <paramref name="configuration"/>.</param>
    /// <param name="configuration">The build configuration.</param>
    /// <param name="arguments">The mock server's arguments (see <see cref="Arguments"/>).</param>
    /// <param name="workingDirectory">The directory relative paths in the arguments are resolved against.</param>
    /// <param name="stateFile">Where to save the state.</param>
    /// <param name="logFile">Where its output goes.</param>
    /// <param name="timeout">How long to wait for it to be ready.</param>
    /// <returns>Its state.</returns>
    /// <exception cref="InvalidOperationException">One is already running, or it exited before being ready.</exception>
    /// <exception cref="TimeoutException">It was not ready in time (it is stopped).</exception>
    public static MockServerState Start(
        AbsolutePath project, string configuration, IReadOnlyList<string> arguments, AbsolutePath workingDirectory,
        AbsolutePath stateFile, AbsolutePath logFile, TimeSpan timeout)
    {
        stateFile = ResolveStatePath(stateFile);
        using var stateLock = AcquireStateLock(stateFile);
        using var running = TryReadLocked(stateFile);
        if (running is not null)
        {
            throw new InvalidOperationException($"A mock server is already running at {running.State.Url} (process {running.State.ProcessId}); stop it first.");
        }

        logFile.Parent.CreateDirectory();
        File.WriteAllText(logFile, string.Empty);

        using var process = MockServerDetachedLaunch.Start(project, configuration, arguments, workingDirectory, logFile);
        var timer = Stopwatch.StartNew();

        try
        {
            while (true)
            {
                var output = ReadShared(logFile);
                if (process.HasExited)
                {
                    throw new InvalidOperationException($"The mock server exited with code {process.ExitCode} before being ready:\n{output}");
                }

                if (output.Split('\n').Select(line => ParseReady(line.Trim())).FirstOrDefault(r => r is not null) is { } ready)
                {
                    var state = new MockServerState(process.Id, ready.Port, ready.Url, logFile);
                    SaveStateLocked(stateFile, state, process);
                    return state;
                }

                if (timer.Elapsed >= timeout)
                {
                    throw new TimeoutException($"The mock server was not ready within {timeout.TotalSeconds:0}s:\n{output}");
                }

                Thread.Sleep(200);
            }
        }
        catch (Exception startupFailure)
        {
            try
            {
                Kill(process);
            }
            catch (Exception cleanupFailure)
            {
                startupFailure.Data["MockServerTasks.CleanupException"] = cleanupFailure;
            }

            throw;
        }
    }

    /// <summary>
    /// The state of the mock server started with <paramref name="stateFile"/>, when it is still running.
    /// Legacy state files without process identity are retired as stale.
    /// </summary>
    /// <param name="stateFile">The state file.</param>
    /// <returns>The state, or <see langword="null"/> when none is running (a stale file is deleted).</returns>
    public static MockServerState? Read(AbsolutePath stateFile)
    {
        stateFile = ResolveStatePath(stateFile);
        using var stateLock = AcquireStateLock(stateFile);
        using var bound = TryReadLocked(stateFile);
        return bound?.State;
    }

    /// <summary>
    /// Stops the mock server started with <paramref name="stateFile"/>, and everything it started.
    /// Legacy state files without process identity are retired without signaling their PID.
    /// </summary>
    /// <param name="stateFile">The state file.</param>
    /// <returns>The stopped server's state, or <see langword="null"/> when none was running.</returns>
    public static MockServerState? Stop(AbsolutePath stateFile)
    {
        stateFile = ResolveStatePath(stateFile);
        using var stateLock = AcquireStateLock(stateFile);
        using var bound = TryReadLocked(stateFile);
        if (bound is null)
        {
            return null;
        }

        Kill(bound.Process);
        DeleteIfExists(stateFile.ToString());
        return bound.State;
    }

    private static BoundMockServerState? TryReadLocked(AbsolutePath stateFile)
    {
        if (!File.Exists(stateFile))
        {
            return null;
        }

        var saved = LoadState(stateFile);
        if (saved is not { ProcessId: > 0, Port: > 0 } || string.IsNullOrWhiteSpace(saved.Url) || string.IsNullOrWhiteSpace(saved.LogFile)
            || string.IsNullOrWhiteSpace(saved.ExecutablePath))
        {
            DeleteIfExists(stateFile.ToString());
            return null;
        }

        var process = TryGetBoundProcess(saved);
        if (process is null)
        {
            DeleteIfExists(stateFile.ToString());
            return null;
        }

        var state = new MockServerState(saved.ProcessId, saved.Port, saved.Url, saved.LogFile);
        return new BoundMockServerState(state, process);
    }

    private static PersistedMockServerState? LoadState(AbsolutePath stateFile)
    {
        try
        {
            return JsonSerializer.Deserialize<PersistedMockServerState>(File.ReadAllText(stateFile));
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static void SaveStateLocked(AbsolutePath stateFile, MockServerState state, Process process)
    {
        var identity = MockServerProcessIdentity.TryCapture(process)
            ?? throw new InvalidOperationException("Could not identify the mock-server process.");
        var saved = new PersistedMockServerState
        {
            ProcessId = state.ProcessId,
            Port = state.Port,
            Url = state.Url,
            LogFile = state.LogFile,
            ProcessStartUtcTicks = identity.StartUtcTicks,
            LinuxStartTicks = identity.LinuxStartTicks,
            LinuxBootId = identity.LinuxBootId,
            ExecutablePath = process.MainModule?.FileName ?? throw new InvalidOperationException("Could not identify the mock-server executable."),
        };

        stateFile.Parent.CreateDirectory();
        var temporary = stateFile.ToString() + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write };
            if (!OperatingSystem.IsWindows())
            {
                options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
            }

            using (var stream = new FileStream(temporary, options))
            {
                JsonSerializer.Serialize(stream, saved);
            }

            File.Move(temporary, stateFile.ToString(), overwrite: true);
        }
        finally
        {
            DeleteIfExists(temporary);
        }
    }

    private static Process? TryGetBoundProcess(PersistedMockServerState state)
    {
        // State saved without this platform's identity never matches, so its process is left alone.
        var identity = new MockServerProcessIdentity(state.ProcessStartUtcTicks, state.LinuxStartTicks, state.LinuxBootId);
        Process? process = null;
        try
        {
            process = Process.GetProcessById(state.ProcessId);
            if (process.HasExited || MockServerProcessIdentity.TryCapture(process) != identity ||
                !string.Equals(process.MainModule?.FileName, state.ExecutablePath, StringComparison.Ordinal))
            {
                process.Dispose();
                return null;
            }

            return process;
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException or Win32Exception)
        {
            process?.Dispose();
            return null;
        }
    }

    private static void Kill(Process process)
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
            // Already exited.
        }

        if (!process.WaitForExit(10_000))
        {
            throw new TimeoutException($"The mock server process {process.Id} did not exit after termination.");
        }
    }

    private static void DeleteIfExists(string path)
    {
        if (File.Exists(path))
        {
            File.Delete(path);
        }
    }

    private static string ReadShared(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    private static FileStream AcquireStateLock(AbsolutePath stateFile)
    {
        var lockFile = AbsolutePath.Create(stateFile.ToString() + ".lock");
        lockFile.Parent.CreateDirectory();
        var timer = Stopwatch.StartNew();
        while (true)
        {
            try
            {
                // Keep the lock file in place; unlinking it can let two callers lock different files.
                return new FileStream(lockFile, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            }
            catch (IOException exception) when (timer.Elapsed < TimeSpan.FromMinutes(2) && IsLockContention(exception))
            {
                Thread.Sleep(50);
            }
        }
    }

    private static bool IsLockContention(IOException exception) => OperatingSystem.IsWindows()
        ? (exception.HResult & 0xFFFF) is 32 or 33
        : exception.HResult is 11 or 35;

    private static AbsolutePath ResolveStatePath(AbsolutePath stateFile) =>
        AbsolutePath.Create(PhysicalPath.Resolve(stateFile.Parent)) / stateFile.Name;

    private sealed class PersistedMockServerState
    {
        public int ProcessId { get; init; }
        public int Port { get; init; }
        public string Url { get; init; } = string.Empty;
        public string LogFile { get; init; } = string.Empty;
        public long? ProcessStartUtcTicks { get; init; }
        public ulong? LinuxStartTicks { get; init; }
        public string? LinuxBootId { get; init; }
        public string? ExecutablePath { get; init; }
    }

    private sealed class BoundMockServerState(MockServerState state, Process process) : IDisposable
    {
        public MockServerState State { get; } = state;
        public Process Process { get; } = process;

        public void Dispose() => Process.Dispose();
    }

    [GeneratedRegex($@"^{ReadyPrefix} port=(?<port>\d+) url=(?<url>\S+)")]
    private static partial Regex ReadyLine();
}
