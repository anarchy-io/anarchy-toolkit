using {{Namespace}}.Composition;
using Anarchy.Toolkit.Runtime.Cli;

namespace {{Namespace}};

/// <summary>The process entry point: runs the command named by the first argument and returns its exit code.</summary>
/// <remarks>
/// No arguments, <c>--help</c> or <c>help</c> list the commands. Register commands and their dependencies in the
/// startup module; this entry point only runs it.
/// </remarks>
public static class EntryPoint
{
    public static Task<int> Main(string[] args) => CliEntryPoint.RunAsync<{{Startup}}>(args);
}
