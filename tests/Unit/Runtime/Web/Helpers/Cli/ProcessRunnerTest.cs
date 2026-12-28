using Anarchy.Toolkit.Runtime.Web.Helpers.Cli;
using Anarchy.Toolkit.Runtime.Web.Helpers.Cli.Exceptions;
using AwesomeAssertions;
using System.Diagnostics;

namespace Anarchy.Toolkit.Tests.Unit.Runtime.Web.Helpers.Cli;

public class ProcessRunnerTest
{
    [Fact]
    public async Task RunAsync_WhenProcessSucceeds_ReturnsTrimmedStandardOutput()
    {
        var (fileName, arguments) = CreateShellCommand(
            OperatingSystem.IsWindows()
                ? "echo    output    "
                : "printf '  output  \\n'");

        var output = await ProcessRunner.RunAsync(fileName, arguments, TestContext.Current.CancellationToken);

        output.Should().Be("output");
    }

    [Fact]
    public async Task RunAsync_WhenProcessFails_ThrowsWithTrimmedStandardError()
    {
        var (fileName, arguments) = CreateShellCommand(
            OperatingSystem.IsWindows()
                ? "echo  failure 1>&2 & exit /b 7"
                : "printf '  failure  \\n' >&2; exit 7");

        var action = () => ProcessRunner.RunAsync(fileName, arguments, TestContext.Current.CancellationToken);

        var exception = (await action.Should().ThrowAsync<ProcessExitCodeException>()).Which;
        exception.ExitCode.Should().Be(7);
        exception.Message.Should().Contain("failure");
    }

    [Fact]
    public async Task RunAsync_WhenCanceled_KillsAndAwaitsTheProcessTree()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        var tempFilePrefix = Path.Combine(Path.GetTempPath(), $"anarchy-process-{Guid.NewGuid():N}");
        var rootPidPath = $"{tempFilePrefix}-root.pid";
        var childPidPath = $"{tempFilePrefix}-child.pid";
        using var cancellationSource = new CancellationTokenSource();
        var command = $"echo $$ > '{rootPidPath}'; sleep 30 & echo $! > '{childPidPath}'; wait";
        var runTask = ProcessRunner.RunAsync("/bin/sh", ["-c", command], cancellationSource.Token);

        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(5));

            while (!File.Exists(childPidPath) ||
                   string.IsNullOrWhiteSpace(await File.ReadAllTextAsync(childPidPath, timeout.Token)))
            {
                await Task.Delay(TimeSpan.FromMilliseconds(20), timeout.Token);
            }

            var childProcessId = int.Parse(await File.ReadAllTextAsync(childPidPath, timeout.Token));
            cancellationSource.Cancel();

            Func<Task> cancellation = async () => {
                await runTask.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
            };
            await cancellation.Should().ThrowAsync<OperationCanceledException>();

            try
            {
                using var childProcess = Process.GetProcessById(childProcessId);
                await childProcess.WaitForExitAsync(TestContext.Current.CancellationToken)
                    .WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
            }
            catch (ArgumentException)
            {
                // The child already exited and was reaped before its Process wrapper was created.
            }
        }
        finally
        {
            cancellationSource.Cancel();

            try
            {
                if (File.Exists(rootPidPath))
                {
                    var rootProcessId = int.Parse(
                        await File.ReadAllTextAsync(rootPidPath, TestContext.Current.CancellationToken));
                    using var rootProcess = Process.GetProcessById(rootProcessId);
                    if (!rootProcess.HasExited)
                    {
                        rootProcess.Kill(entireProcessTree: true);
                        await rootProcess.WaitForExitAsync(TestContext.Current.CancellationToken);
                    }
                }

                if (File.Exists(childPidPath))
                {
                    var childProcessId = int.Parse(
                        await File.ReadAllTextAsync(childPidPath, TestContext.Current.CancellationToken));
                    using var childProcess = Process.GetProcessById(childProcessId);
                    if (!childProcess.HasExited)
                    {
                        childProcess.Kill();
                        await childProcess.WaitForExitAsync(TestContext.Current.CancellationToken);
                    }
                }

                await runTask.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
            }
            catch (OperationCanceledException)
            {
                // Expected when the test canceled the process.
            }
            catch (ArgumentException)
            {
                // The child already exited and was reaped before its Process wrapper was created.
            }
            catch (InvalidOperationException)
            {
                // The process exited between checking HasExited and killing it.
            }
            catch (TimeoutException)
            {
                // The assertion above reports a process runner that did not finish in time.
            }

            File.Delete(rootPidPath);
            File.Delete(childPidPath);
        }
    }

    private static (string FileName, string[] Arguments) CreateShellCommand(string command)
    {
        return OperatingSystem.IsWindows()
            ? (Environment.GetEnvironmentVariable("ComSpec") ?? "cmd.exe", ["/c", command])
            : ("/bin/sh", ["-c", command]);
    }
}
