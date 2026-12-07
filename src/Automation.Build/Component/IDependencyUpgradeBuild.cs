using Anarchy.Toolkit.Automation.Build.Component.Tasks;
using Fallout.Common;
using Serilog;

namespace Anarchy.Toolkit.Automation.Build.Component;

/// <summary>
/// Optional interactive NuGet dependency maintenance, powered by the library of
/// <see href="https://github.com/dotnet-outdated/dotnet-outdated">dotnet-outdated</see>.
/// </summary>
public interface IDependencyUpgradeBuild : IStandardBuild
{
    /// <summary>
    /// How far packages may be upgraded (<c>--dependency-version-lock</c>): <c>Major</c> (the default) keeps the major
    /// version, <c>Minor</c> keeps the minor version, <c>None</c> allows any version. Case-insensitive.
    /// </summary>
    [Parameter("Dependency version lock: Major, Minor or None")]
    string DependencyVersionLock => TryGetValue(() => DependencyVersionLock) ?? Preference<string>("dependencies.versionLock") ?? "Major";

    /// <summary>
    /// Deprecated and ignored (<c>--dependency-install-tool</c>): <see cref="UpgradeDependencies"/> embeds the
    /// dotnet-outdated library and no longer installs the global <c>dotnet-outdated-tool</c>.
    /// </summary>
    [Obsolete("UpgradeDependencies no longer installs the global dotnet-outdated-tool; this parameter is ignored and will be removed.")]
    [Parameter("Deprecated and ignored: dotnet-outdated is embedded, no global tool is installed")]
    bool DependencyInstallTool => TryGetValue<bool?>(() => DependencyInstallTool) ?? false;

    /// <summary>
    /// Whether to upgrade the outdated dependencies without asking (<c>--dependency-upgrade</c>). Defaults to
    /// <see langword="false"/>.
    /// </summary>
    [Parameter("Allow upgrading dependencies without prompting")]
    bool DependencyUpgrade => TryGetValue<bool?>(() => DependencyUpgrade) ?? false;

    /// <summary>
    /// Lists outdated packages, then upgrades them (including centrally pinned transitive packages in
    /// <c>Directory.Packages.props</c>) and restores, using the embedded
    /// <see href="https://github.com/dotnet-outdated/dotnet-outdated">dotnet-outdated</see> library. A confirmation not
    /// granted by <see cref="DependencyUpgrade"/> is asked interactively, and answered no on CI, on a server build or
    /// with redirected input.
    /// </summary>
    Target UpgradeDependencies => d => d.Description("List and optionally upgrade outdated NuGet packages (powered by dotnet-outdated)")
        .Executes(() => {
#pragma warning disable CS0618 // Read only to warn about the deprecated parameter.
            if (DependencyInstallTool)
            {
                Log.Warning("--dependency-install-tool is deprecated and ignored: dotnet-outdated is embedded, no global tool is installed.");
            }
#pragma warning restore CS0618
            DependencyUpgradeTasks.Run(Solution.Path, DependencyVersionLock, DependencyUpgrade,
                !IsServerBuild && !IsCiBuild && !Console.IsInputRedirected, verbosity: ToolVerbosity);
        });
}
