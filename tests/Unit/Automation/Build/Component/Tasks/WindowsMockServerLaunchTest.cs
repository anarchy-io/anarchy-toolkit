using Anarchy.Toolkit.Automation.Build.Component.Tasks;
using AwesomeAssertions;

namespace Anarchy.Toolkit.Tests.Unit.Automation.Build.Component.Tasks;

public class WindowsMockServerLaunchTest
{
    [Fact]
    public void BuildCommandLine_EncodesLiteralArgumentsWithWhitespaceAndQuotes()
    {
        var commandLine = WindowsMockServerLaunch.BuildCommandLine([
            "dotnet",
            "run",
            "--project",
            @"C:\work folder\Runtime.Web.MockServer.csproj",
            "--label",
            "hello \"world\" & | ^ $"
        ]);

        commandLine.Should()
            .Be("dotnet run --project \"C:\\work folder\\Runtime.Web.MockServer.csproj\" --label \"hello \\\"world\\\" & | ^ $\"");
    }

    [Fact]
    public void BuildCommandLine_EncodesTrailingBackslashesInsideQuotedArguments()
    {
        var commandLine = WindowsMockServerLaunch.BuildCommandLine([
            "dotnet",
            "run",
            "--output",
            @"C:\logs with spaces\"
        ]);

        commandLine.Should()
            .Be("dotnet run --output \"C:\\logs with spaces\\\\\"");
    }

    [Fact]
    public async Task Start_OnWindowsWritesNativeChildOutputToPersistentLog()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        var temporary = Directory.CreateTempSubdirectory("anarchy native logging-");
        try
        {
            var log = Path.Combine(temporary.FullName, "child log.txt");
            var executable = Path.Combine(Environment.SystemDirectory, "hostname.exe");
            using var process = WindowsMockServerLaunch.Start([executable], temporary.FullName, log);
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(10));
            try
            {
                await process.WaitForExitAsync(timeout.Token);
            }
            finally
            {
                if (!process.HasExited)
                {
                    process.Kill();
                    await process.WaitForExitAsync(CancellationToken.None);
                }
            }

            process.ExitCode.Should().Be(0);
            (await File.ReadAllTextAsync(log, TestContext.Current.CancellationToken)).Trim().Should().NotBeEmpty();
        }
        finally
        {
            temporary.Delete(recursive: true);
        }
    }
}
