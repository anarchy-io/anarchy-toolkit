using Anarchy.Toolkit.Testing.Automation.Helpers;

namespace Anarchy.Toolkit.Testing.Automation;

/// <summary>Runs the <c>anarchy-toolkit</c> CLI with the given arguments in a working directory; fails on a non-zero exit.</summary>
public delegate Task ToolkitCliCommand(string workingDirectory, IReadOnlyList<string> arguments, CancellationToken cancellationToken);

/// <summary>Builds <see cref="ToolkitCliCommand"/>s that run the CLI as a process.</summary>
public static class ToolkitCli
{
    /// <summary>The installed global or local tool command.</summary>
    public const string ToolCommand = "anarchy-toolkit";

    /// <summary>
    /// Runs <paramref name="fileName"/> with <paramref name="prefixArguments"/> before the CLI arguments, for example
    /// <c>Process("dotnet", "anarchy-toolkit")</c> for a local tool or <c>Process("dotnet", "run", "--project", path, "--")</c>.
    /// </summary>
    public static ToolkitCliCommand Process(string fileName = ToolCommand, params string[] prefixArguments) =>
        (directory, arguments, cancellationToken) =>
            ProcessRunner.RunAsync(directory, fileName, [.. prefixArguments, .. arguments], cancellationToken: cancellationToken);
}
