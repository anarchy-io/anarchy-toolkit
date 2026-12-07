using System.ComponentModel;
using System.Diagnostics;

namespace Anarchy.Toolkit.Automation.Build.Cli.Service.SelfUpdate;

/// <summary>Updates the tool with <c>dotnet tool update</c> and re-runs it, inheriting the console.</summary>
/// <param name="workingDirectory">The directory the processes run in (where a local tool manifest is found).</param>
public sealed class DotNetToolInstaller(string workingDirectory) : IToolInstaller
{
    /// <inheritdoc />
    public bool Update(ToolInstallation installation, string version) =>
        Run("dotnet", installation.UpdateArguments(version), new Dictionary<string, string>()) == 0;

    /// <inheritdoc />
    public int? Rerun(
        ToolInstallation installation, IReadOnlyList<string> args, IReadOnlyDictionary<string, string> environment)
    {
        var (fileName, arguments) = installation.RerunCommand(args);
        return Run(fileName, arguments, environment);
    }

    private int? Run(string fileName, IReadOnlyList<string> arguments, IReadOnlyDictionary<string, string> environment)
    {
        var startInfo = new ProcessStartInfo(fileName) { UseShellExecute = false, WorkingDirectory = workingDirectory };
        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        foreach (var (name, value) in environment)
        {
            startInfo.Environment[name] = value;
        }

        try
        {
            using var process = Process.Start(startInfo);
            if (process is null)
            {
                return null;
            }

            process.WaitForExit();
            return process.ExitCode;
        }
        catch (Exception exception) when (exception is Win32Exception or IOException or InvalidOperationException)
        {
            return null;
        }
    }
}
