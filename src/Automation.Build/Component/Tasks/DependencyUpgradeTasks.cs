using Anarchy.Toolkit.Automation.Build.Helpers.Consoles;
using Anarchy.Toolkit.Automation.Core.Entity;
using Anarchy.Toolkit.Automation.Core.Service;
using Fallout.Common.Tools.DotNet;
using Serilog;

namespace Anarchy.Toolkit.Automation.Build.Component.Tasks;

/// <summary>
/// Lists outdated NuGet packages and upgrades them, including centrally pinned transitive packages in
/// <c>Directory.Packages.props</c>. Powered by the library of
/// <see href="https://github.com/dotnet-outdated/dotnet-outdated">dotnet-outdated</see> (see <see cref="DependencyUpgrader"/>).
/// </summary>
internal static class DependencyUpgradeTasks
{
    /// <summary>
    /// Lists outdated packages, then (after confirmation, unless <paramref name="upgrade"/> grants it) upgrades them and
    /// restores. Without <paramref name="interactive"/> every confirmation is answered no. <paramref name="versionLock"/>
    /// is <c>Major</c>, <c>Minor</c> or <c>None</c> (case-insensitive).
    /// </summary>
    /// <exception cref="ArgumentException">Thrown when <paramref name="versionLock"/> is not a known lock.</exception>
    /// <exception cref="InvalidOperationException">Thrown when the solution cannot be analysed, upgraded or restored.</exception>
    /// <remarks>Quiet verbosity suppresses status output; failures remain visible. Null keeps existing output.</remarks>
    internal static void Run(string solution, string versionLock, bool upgrade, bool interactive,
                             DependencyUpgrader? upgrader = null, DotNetVerbosity? verbosity = null)
    {
        var normalized = ParseLock(versionLock);
        upgrader ??= DependencyUpgrader.CreateDefault(message => Log.Warning("{Message}", message));
        bool Confirm(string question) => interactive && BuildConsole.Confirm(question);
        void Info(string message)
        {
            if (verbosity != DotNetVerbosity.quiet)
            {
                Log.Information("{Message}", message);
            }
        }

        BuildConsole.Section($"Outdated packages (version lock: {normalized})", verbosity: verbosity);
        // Fallout target actions do not receive a caller token.
        var outdated = upgrader.FindOutdatedAsync(solution, new OutdatedPackageQuery { VersionLock = normalized }, CancellationToken.None)
            .GetAwaiter().GetResult();
        if (outdated.Count == 0)
        {
            BuildConsole.Success("All packages are up to date.", verbosity: verbosity);
            return;
        }

        foreach (var package in outdated)
        {
            Info($"{package.Name}: {package.Current} -> {package.Latest}{(package.IsCentralTransitivePin ? " (central transitive pin)" : "")}");
        }

        if (!upgrade && !Confirm($"Upgrade all outdated dependencies (version lock: {normalized})?"))
        {
            BuildConsole.Skipped("Dependency upgrade skipped.", verbosity: verbosity);
            return;
        }

        BuildConsole.Section("Upgrading dependencies", verbosity: verbosity);
        upgrader.Upgrade(solution, outdated, Info);
        BuildConsole.Success("Dependencies upgraded.", verbosity: verbosity);
    }

    /// <summary>
    /// Parses <paramref name="versionLock"/> (<c>Major</c>, <c>Minor</c> or <c>None</c>, case-insensitive).
    /// </summary>
    /// <exception cref="ArgumentException">Thrown when the lock is unknown.</exception>
    internal static DependencyVersionLock ParseLock(string versionLock) =>
        new[] { DependencyVersionLock.Major, DependencyVersionLock.Minor, DependencyVersionLock.None }
            .Cast<DependencyVersionLock?>()
            .FirstOrDefault(value => value.ToString()!.Equals(versionLock, StringComparison.OrdinalIgnoreCase))
        ?? throw new ArgumentException("Dependency version lock must be Major, Minor or None.");
}
