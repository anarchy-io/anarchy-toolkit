using Anarchy.Toolkit.Testing.Automation;
using Anarchy.Toolkit.Testing.Automation.Helpers;
using AwesomeAssertions;
using System.Diagnostics;

namespace Anarchy.Toolkit.Tests.Unit.Testing.Automation.Helpers;

public sealed class ProcessRunnerTest
{
    [Fact]
    public async Task RunAsync_FailureIncludesBothCapturedStreams()
    {
        var (command, arguments) = ShellCommand(
            OperatingSystem.IsWindows()
                ? "echo output & echo failure 1>&2 & exit /b 7"
                : "printf 'output\\n'; printf 'failure\\n' >&2; exit 7");
        var action = () => ProcessRunner.RunAsync(Directory.GetCurrentDirectory(), command, arguments,
            cancellationToken: TestContext.Current.CancellationToken);

        var exception = (await action.Should().ThrowAsync<PresetVerificationException>()).Which;
        exception.Message.Should().Contain("exited with 7").And.Contain("output").And.Contain("failure");
    }

    [Fact]
    public async Task RunAsync_CancellationKillsAndAwaitsTheProcessTree()
    {
        var pidPath = Path.Combine(Path.GetTempPath(), $"anarchy-testing-process-{Guid.NewGuid():N}.pid");
        var (command, arguments) = LongRunningCommand(pidPath);
        var environment = OperatingSystem.IsWindows()
            ? new Dictionary<string, string> { ["ANARCHY_CHILD_PID_PATH"] = pidPath }
            : null;
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var run = ProcessRunner.RunAsync(Directory.GetCurrentDirectory(), command, arguments, environment,
            cancellation.Token);

        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(5));
            var childProcessId = await ReadProcessIdAsync(pidPath, timeout.Token);

            await cancellation.CancelAsync();

            var wait = async () => await run.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
            await wait.Should().ThrowAsync<OperationCanceledException>();
            await AssertProcessExitedAsync(childProcessId);
        }
        finally
        {
            await cancellation.CancelAsync();
            await BestEffortCleanupAsync(pidPath, run, TestContext.Current.CancellationToken);
        }
    }

    private static (string Command, string[] Arguments) LongRunningCommand(string pidPath)
    {
        if (OperatingSystem.IsWindows())
        {
            var script = """
                $child = Start-Process -FilePath powershell.exe -ArgumentList '-NoProfile','-NonInteractive','-Command','Start-Sleep -Seconds 30' -PassThru
                [IO.File]::WriteAllText($env:ANARCHY_CHILD_PID_PATH, $child.Id.ToString())
                $child.WaitForExit()
                """;
            return ("powershell.exe", ["-NoProfile", "-NonInteractive", "-Command", script]);
        }

        return ("/bin/sh", ["-c", $"sleep 30 & echo $! > '{pidPath}'; wait"]);
    }

    private static (string Command, string[] Arguments) ShellCommand(string command) =>
        OperatingSystem.IsWindows()
            ? (Environment.GetEnvironmentVariable("ComSpec") ?? "cmd.exe", ["/c", command])
            : ("/bin/sh", ["-c", command]);

    private static async Task<int> ReadProcessIdAsync(string pidPath, CancellationToken cancellationToken)
    {
        while (!File.Exists(pidPath))
        {
            await Task.Delay(TimeSpan.FromMilliseconds(20), cancellationToken);
        }

        while (true)
        {
            var text = await File.ReadAllTextAsync(pidPath, cancellationToken);
            if (int.TryParse(text.Trim(), out var processId))
            {
                return processId;
            }

            await Task.Delay(TimeSpan.FromMilliseconds(20), cancellationToken);
        }
    }

    private static async Task AssertProcessExitedAsync(int processId)
    {
        try
        {
            using var process = Process.GetProcessById(processId);
            await process.WaitForExitAsync(TestContext.Current.CancellationToken)
                .WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        }
        catch (ArgumentException)
        {
            // The process exited before a handle could be opened.
        }
    }

    private static async Task BestEffortCleanupAsync(string pidPath, Task task, CancellationToken cancellationToken)
    {
        try
        {
            if (File.Exists(pidPath) && int.TryParse(await File.ReadAllTextAsync(pidPath, cancellationToken), out var processId))
            {
                using var process = Process.GetProcessById(processId);
                if (!process.HasExited)
                {
                    process.Kill(entireProcessTree: true);
                    await process.WaitForExitAsync(cancellationToken);
                }
            }
        }
        catch (ArgumentException)
        {
            // The process already exited.
        }

        try
        {
            await task.WaitAsync(TimeSpan.FromSeconds(5), cancellationToken);
        }
        catch (OperationCanceledException)
        {
            // Expected after the process runner is canceled.
        }
        catch (TimeoutException)
        {
            // The assertion above reports a runner that did not finish in time.
        }

        File.Delete(pidPath);
    }
}
