using System.Reflection;

namespace Anarchy.Toolkit.Automation.Build.Cli.Service;

/// <summary>The running <c>anarchy-toolkit</c> tool's version.</summary>
public static class ToolVersion
{
    /// <summary>
    /// The tool's package version: its informational version without the <c>+commit</c> suffix, or <c>0.0.0</c> when
    /// the assembly carries none.
    /// </summary>
    public static string Current { get; } = Of(typeof(ToolVersion).Assembly);

    /// <summary>Reads the package version of <paramref name="assembly"/>.</summary>
    /// <param name="assembly">The assembly whose informational version is read.</param>
    /// <returns>The version without the <c>+commit</c> suffix, or <c>0.0.0</c>.</returns>
    public static string Of(Assembly assembly) =>
        assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0] is { Length: > 0 } version
            ? version
            : "0.0.0";
}
