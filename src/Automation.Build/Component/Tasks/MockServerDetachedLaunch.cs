using Fallout.Common.IO;
using System.Diagnostics;

namespace Anarchy.Toolkit.Automation.Build.Component.Tasks;

internal static class MockServerDetachedLaunch
{
    // The shell opens the persistent log; the actual server replaces the shell under the same PID.
    private const string UnixLauncherScript = "log_file=$1; shift; exec \"$@\" >>\"$log_file\" 2>&1 < /dev/null";

    internal static Process Start(
        AbsolutePath project, string configuration, IReadOnlyList<string> arguments, AbsolutePath workingDirectory, AbsolutePath logFile)
    {
        var command = BuildDotNetRunCommand(project, configuration, arguments);
        if (OperatingSystem.IsWindows())
        {
            return WindowsMockServerLaunch.Start(command, workingDirectory, logFile);
        }

        var start = BuildUnixStartInfo(workingDirectory, logFile, command);
        return Process.Start(start) ?? throw new InvalidOperationException("Could not start the mock server.");
    }

    internal static IReadOnlyList<string> BuildDotNetRunCommand(AbsolutePath project, string configuration, IReadOnlyList<string> arguments) =>
        ["dotnet", "run", "--project", project.ToString(), "--configuration", configuration, "--no-build", "--no-launch-profile", "--", .. arguments];

    internal static ProcessStartInfo BuildUnixStartInfo(AbsolutePath workingDirectory, AbsolutePath logFile, IReadOnlyList<string> command)
    {
        var start = new ProcessStartInfo("/bin/sh") { WorkingDirectory = workingDirectory, UseShellExecute = false };
        start.Environment["NO_COLOR"] = "1";
        foreach (var argument in new[] { "-c", UnixLauncherScript, "mock-server-launch", logFile.ToString() }.Concat(command))
        {
            start.ArgumentList.Add(argument);
        }

        return start;
    }
}
