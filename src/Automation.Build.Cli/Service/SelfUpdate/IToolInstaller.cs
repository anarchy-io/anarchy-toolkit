namespace Anarchy.Toolkit.Automation.Build.Cli.Service.SelfUpdate;

/// <summary>Updates the installed tool and re-runs commands on the new version.</summary>
public interface IToolInstaller
{
    /// <summary>Updates the tool to <paramref name="version"/>.</summary>
    /// <param name="installation">How the tool is installed.</param>
    /// <param name="version">The version to install.</param>
    /// <returns><c>true</c> if the update succeeded.</returns>
    bool Update(ToolInstallation installation, string version);

    /// <summary>Runs the tool again with <paramref name="args"/>, inheriting the console, and waits for it.</summary>
    /// <param name="installation">How the tool is installed.</param>
    /// <param name="args">The original command-line arguments.</param>
    /// <param name="environment">Extra environment variables for the new process.</param>
    /// <returns>The exit code, or <c>null</c> if the process could not be started.</returns>
    int? Rerun(ToolInstallation installation, IReadOnlyList<string> args, IReadOnlyDictionary<string, string> environment);
}
