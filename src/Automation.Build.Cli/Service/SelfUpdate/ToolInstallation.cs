namespace Anarchy.Toolkit.Automation.Build.Cli.Service.SelfUpdate;

/// <summary>How the running tool is installed, and the commands that update and re-run it.</summary>
/// <param name="Kind">The kind of installation.</param>
/// <param name="ToolPath">
/// The tool directory for <see cref="ToolInstallationKind.Global"/> and <see cref="ToolInstallationKind.ToolPath"/>;
/// otherwise <c>null</c>.
/// </param>
/// <param name="IsWindows">Whether the tool runs on Windows, where an installed shim cannot be replaced while running.</param>
public sealed record ToolInstallation(ToolInstallationKind Kind, string? ToolPath, bool IsWindows)
{
    /// <summary>The NuGet package id of the tool.</summary>
    public const string PackageId = "Anarchy.Toolkit.Automation.Build.Cli";

    /// <summary>The command name of the tool.</summary>
    public const string CommandName = "anarchy-toolkit";

    /// <summary>An installation that cannot be updated.</summary>
    public static ToolInstallation Unknown { get; } = new(ToolInstallationKind.Unknown, null, false);

    /// <summary>
    /// Whether the tool can update itself while running: local tools always, global and tool-path ones except on Windows.
    /// </summary>
    public bool CanUpdateInPlace =>
        Kind == ToolInstallationKind.Local || (Kind != ToolInstallationKind.Unknown && !IsWindows);

    /// <summary>Detects the installation from where the tool's assemblies are.</summary>
    /// <param name="baseDirectory">The directory of the running assemblies (<see cref="AppContext.BaseDirectory"/>).</param>
    /// <param name="globalPackagesFolder">The NuGet global packages folder, or <c>null</c> if unknown.</param>
    /// <param name="cliHome">The dotnet CLI home (<c>DOTNET_CLI_HOME</c> or the user profile).</param>
    /// <param name="isWindows">Whether the tool runs on Windows.</param>
    /// <returns>The detected installation; <see cref="Unknown"/> when it is not a .NET tool installation.</returns>
    public static ToolInstallation Detect(string baseDirectory, string? globalPackagesFolder, string cliHome, bool isWindows)
    {
        var segments = Split(baseDirectory);
        for (var i = 0; i < segments.Length - 1; i++)
        {
            if (segments[i].Equals(".store", StringComparison.OrdinalIgnoreCase)
                && segments[i + 1].Equals(PackageId, StringComparison.OrdinalIgnoreCase))
            {
                var toolPath = Join(segments[..i], baseDirectory);
                var isGlobal = string.Equals(
                    Normalize(toolPath),
                    Normalize(Path.Combine(cliHome, ".dotnet", "tools")),
                    isWindows ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
                return new ToolInstallation(
                    isGlobal ? ToolInstallationKind.Global : ToolInstallationKind.ToolPath, toolPath, isWindows);
            }
        }

        if (!string.IsNullOrEmpty(globalPackagesFolder))
        {
            var packages = Split(globalPackagesFolder);
            if (segments.Length > packages.Length + 1
                && packages.SequenceEqual(segments[..packages.Length], StringComparer.OrdinalIgnoreCase)
                && segments[packages.Length].Equals(PackageId, StringComparison.OrdinalIgnoreCase))
            {
                return new ToolInstallation(ToolInstallationKind.Local, null, isWindows);
            }
        }

        return Unknown;
    }

    /// <summary>Returns the <c>dotnet</c> arguments that update the tool to <paramref name="version"/>.</summary>
    /// <param name="version">The version to install.</param>
    /// <returns>The arguments, without <c>dotnet</c>; empty for <see cref="ToolInstallationKind.Unknown"/>.</returns>
    public IReadOnlyList<string> UpdateArguments(string version) => Kind switch
    {
        ToolInstallationKind.Global => ["tool", "update", "--global", PackageId, "--version", version],
        ToolInstallationKind.ToolPath => ["tool", "update", "--tool-path", ToolPath!, PackageId, "--version", version],
        ToolInstallationKind.Local => ["tool", "update", PackageId, "--version", version],
        _ => []
    };

    /// <summary>Returns the update command to show the user.</summary>
    /// <param name="version">The version to install.</param>
    /// <returns>The command line, e.g. <c>dotnet tool update --global ...</c>.</returns>
    public string UpdateCommand(string version) =>
        string.Join(' ', UpdateArguments(version).Select(Quote).Prepend("dotnet"));

    /// <summary>Returns the executable and arguments that re-run the tool with <paramref name="args"/>.</summary>
    /// <param name="args">The original command-line arguments.</param>
    /// <returns>The executable to start and its arguments.</returns>
    public (string FileName, IReadOnlyList<string> Arguments) RerunCommand(IReadOnlyList<string> args) =>
        Kind == ToolInstallationKind.Local
            ? ("dotnet", ["tool", "run", CommandName, "--", .. args])
            : (Path.Combine(ToolPath!, IsWindows ? CommandName + ".exe" : CommandName), [.. args]);

    private static string Quote(string argument) =>
        argument.Length > 0 && !argument.Any(char.IsWhiteSpace) ? argument : "\"" + argument + "\"";

    private static string[] Split(string path) =>
        path.Split(['/', '\\'], StringSplitOptions.RemoveEmptyEntries);

    private static string Join(string[] segments, string original)
    {
        var separator = original.Contains('\\') && !original.Contains('/') ? "\\" : "/";
        var joined = string.Join(separator, segments);
        return original.StartsWith('/') || original.StartsWith('\\') ? separator + joined : joined;
    }

    private static string Normalize(string path) => string.Join('/', Split(path));
}
