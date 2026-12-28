using Anarchy.Toolkit.Automation.Core.Entity;
using Anarchy.Toolkit.Automation.Core.Service.Exceptions;
using DotNetOutdated.Core;
using DotNetOutdated.Core.Models;
using DotNetOutdated.Core.Services;
using NuGet.Credentials;
using NuGet.Versioning;
using System.IO.Abstractions;
using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace Anarchy.Toolkit.Automation.Core.Service;

/// <summary>
/// Finds and upgrades a solution's outdated NuGet packages, including transitive packages pinned centrally in
/// <c>Directory.Packages.props</c>.
/// </summary>
/// <remarks>
/// Powered by <c>DotNetOutdatedTool.Core</c>, the library behind
/// <see href="https://github.com/dotnet-outdated/dotnet-outdated">dotnet-outdated</see>: it analyses the restore graph,
/// resolves the newest versions from the solution's NuGet sources and rewrites the references (central versions,
/// MSBuild properties and version ranges included). No global tool is needed.
/// </remarks>
/// <example>
/// <code language="csharp">
/// var upgrader = DependencyUpgrader.CreateDefault();
/// var outdated = await upgrader.FindOutdatedAsync("Shop.sln", new OutdatedPackageQuery(), cancellationToken);
/// upgrader.Upgrade("Shop.sln", outdated, Console.WriteLine);
/// </code>
/// </example>
public sealed class DependencyUpgrader
{
    private const int TransitiveDepth = 20;
    private readonly IProjectAnalysisService _analysis;
    private readonly INuGetPackageResolutionService _resolution;
    private readonly IDotNetPackageService _packages;
    private readonly IDotNetRestoreService _restore;

    internal DependencyUpgrader(IProjectAnalysisService analysis, INuGetPackageResolutionService resolution,
                                IDotNetPackageService packages, IDotNetRestoreService restore)
    {
        _analysis = analysis;
        _resolution = resolution;
        _packages = packages;
        _restore = restore;
    }

    /// <summary>
    /// Creates an upgrader running the <c>dotnet</c> on the <c>PATH</c> and the solution's NuGet sources and credentials.
    /// </summary>
    /// <param name="warn">Receives warnings, such as a version expression replaced by a literal; <see langword="null"/> discards them.</param>
    /// <returns>A new <see cref="DependencyUpgrader"/>.</returns>
    public static DependencyUpgrader CreateDefault(Action<string>? warn = null)
    {
        var fileSystem = new FileSystem();
        var runner = new DotNetRunner();
        var variables = new VariableTrackingService(fileSystem, warn);
        return new DependencyUpgrader(
            new ProjectAnalysisService(new DependencyGraphService(runner, fileSystem), new DotNetRestoreService(runner, fileSystem), fileSystem),
            new NuGetPackageResolutionService(new NuGetPackageInfoService()),
            new DotNetPackageService(runner, fileSystem, variables, warn!),
            new DotNetRestoreService(runner, fileSystem));
    }

    /// <summary>
    /// Restores <paramref name="solution"/> and lists its outdated packages: direct references (except the SDK's
    /// implicit ones) and, when <see cref="OutdatedPackageQuery.IncludeCentralTransitivePins"/> is set, transitive
    /// packages pinned in the root <c>Directory.Packages.props</c>.
    /// </summary>
    /// <param name="solution">The solution or project file.</param>
    /// <param name="query">Which packages to consider and how far they may be upgraded.</param>
    /// <param name="cancellationToken">Stops further work at the next cancellation check.</param>
    /// <returns>The outdated packages, by name.</returns>
    /// <remarks>
    /// In-progress restore, analysis and version lookups cannot be interrupted by the resolver. Cancellation is
    /// checked before each such operation and before returning the results.
    /// </remarks>
    /// <exception cref="DependencyUpgradeException">Thrown when the solution cannot be restored or analysed.</exception>
    public async Task<IReadOnlyList<OutdatedPackage>> FindOutdatedAsync(string solution, OutdatedPackageQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        solution = Path.GetFullPath(solution);
        cancellationToken.ThrowIfCancellationRequested();
        Require(_restore.Restore(solution), $"Restoring {solution}");
        cancellationToken.ThrowIfCancellationRequested();
        DefaultCredentialServiceUtility.SetupDefaultCredentialService(NuGet.Common.NullLogger.Instance, nonInteractive: true);
        List<Project> projects;
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            projects = await _analysis.AnalyzeProjectAsync(solution, false, query.IncludeCentralTransitivePins, TransitiveDepth, null).ConfigureAwait(false)
                       ?? [];
        }
        catch (Exception exception) when (exception is DotNetOutdated.Core.Exceptions.CommandValidationException or InvalidOperationException)
        {
            throw new DependencyUpgradeException($"Could not analyse {solution}: {exception.Message}", exception);
        }

        cancellationToken.ThrowIfCancellationRequested();
        var pins = query.IncludeCentralTransitivePins ? CentralPins(Path.GetDirectoryName(solution)!) : null;
        var candidates = new List<(string Name, bool Transitive, Project Project, TargetFramework Framework, Dependency Dependency)>();
        foreach (var project in projects)
        {
            foreach (var framework in project.TargetFrameworks)
            {
                foreach (var dependency in framework.Dependencies.Values)
                {
                    if (dependency.IsAutoReferenced || dependency.ResolvedVersion is null || dependency.VersionRange.MinVersion is null
                        || (query.Include is { } include && !include(dependency.Name)))
                    {
                        continue;
                    }

                    if (dependency.IsTransitive && (pins is null || !pins.Contains(dependency.Name)
                                                                 || !IsGovernedBy(project.FilePath, pins.Root)))
                    {
                        continue;
                    }

                    candidates.Add((dependency.Name, dependency.IsTransitive, project, framework, dependency));
                }
            }
        }

        var versionLock = query.VersionLock switch
        {
            DependencyVersionLock.None => VersionLock.None,
            DependencyVersionLock.Minor => VersionLock.Minor,
            _ => VersionLock.Major
        };
        var resolved = await Task.WhenAll(candidates.Select(async candidate => {
            cancellationToken.ThrowIfCancellationRequested();
            var latest = await _resolution.ResolvePackageVersions(candidate.Name, candidate.Dependency.ResolvedVersion!,
                candidate.Project.Sources, candidate.Transitive ? new VersionRange(candidate.Dependency.ResolvedVersion) : candidate.Dependency.VersionRange, versionLock,
                PrereleaseReporting.Auto, null, candidate.Framework.Name, candidate.Project.FilePath,
                candidate.Dependency.IsDevelopmentDependency).ConfigureAwait(false);
            return (Candidate: candidate, Latest: latest);
        })).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();

        // A package referenced directly anywhere is upgraded in its references; only purely transitive ones are pins.
        return resolved.Where(item => item.Latest is not null && item.Latest > item.Candidate.Dependency.ResolvedVersion)
            .GroupBy(item => item.Candidate.Name, StringComparer.OrdinalIgnoreCase)
            .Select(group => {
                var direct = group.Where(item => !item.Candidate.Transitive).ToArray();
                var selected = direct.Length > 0 ? direct : group.ToArray();
                return new OutdatedPackage(group.First().Candidate.Name,
                    selected.Min(item => item.Candidate.Dependency.ResolvedVersion)!,
                    selected.Max(item => item.Latest)!,
                    direct.Length == 0,
                    selected.Select(item => new OutdatedPackageReference(item.Candidate.Project.FilePath,
                        item.Candidate.Framework.Name.GetShortFolderName(), item.Candidate.Dependency.VersionRange,
                        item.Candidate.Dependency.ResolvedVersion!)).ToArray());
            })
            .OrderBy(package => package.Name, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    /// <summary>
    /// Upgrades <paramref name="packages"/>: central transitive pins first, in the root <c>Directory.Packages.props</c>,
    /// then the direct references (their central versions or project references), then restores
    /// <paramref name="solution"/> to verify the result.
    /// </summary>
    /// <param name="solution">The solution or project file the packages were found in.</param>
    /// <param name="packages">The packages to upgrade, as returned by <see cref="FindOutdatedAsync"/>.</param>
    /// <param name="log">Receives progress messages.</param>
    /// <exception cref="DependencyUpgradeException">
    /// Thrown when a reference cannot be updated or the restore fails; earlier changes are kept for review.
    /// </exception>
    public void Upgrade(string solution, IReadOnlyCollection<OutdatedPackage> packages, Action<string> log)
    {
        ArgumentNullException.ThrowIfNull(packages);
        ArgumentNullException.ThrowIfNull(log);
        solution = Path.GetFullPath(solution);
        var props = Path.Combine(Path.GetDirectoryName(solution)!, "Directory.Packages.props");
        var pins = packages.Where(package => package.IsCentralTransitivePin).ToArray();
        if (pins.Length > 0 && File.Exists(props))
        {
            UpdateCentralVersions(props, pins.SelectMany(package => package.References.Select(reference =>
                (reference.ProjectPath, package.Name, reference.Resolved, package.Latest))), log);
        }

        var failures = new List<string>();
        foreach (var package in packages.Where(package => !package.IsCentralTransitivePin))
        {
            log($"Upgrading {package.Name} from {package.Current} to {package.Latest}");
            foreach (var reference in package.References)
            {
                var status = _packages.AddPackage(reference.ProjectPath, package.Name, reference.Framework,
                    UpgradedRange(reference.VersionRange, package.Latest), noRestore: true, ignoreFailedSources: false);
                if (!status.IsSuccess)
                {
                    failures.Add($"{package.Name} in {reference.ProjectPath}: {status.Errors.Trim()} {status.Output.Trim()}".Trim());
                }
            }
        }

        if (failures.Count > 0)
        {
            throw new DependencyUpgradeException("Some packages could not be upgraded:" + Environment.NewLine + string.Join(Environment.NewLine, failures));
        }

        log($"Restoring {solution}");
        Require(_restore.Restore(solution), $"Restoring {solution}");
    }

    /// <summary>
    /// Applies <paramref name="upgrades"/> (project, package, resolved and latest versions) to the unconditional
    /// <c>PackageVersion</c> items of <paramref name="props"/> that hold the resolved version, considering only projects
    /// governed by that file and preserving its formatting and encoding.
    /// </summary>
    internal static void UpdateCentralVersions(string props, IEnumerable<(string Project, string Name, NuGetVersion Current, NuGetVersion Latest)> upgrades,
                                               Action<string>? log = null)
    {
        var root = Path.GetDirectoryName(Path.GetFullPath(props))!;
        var updates = upgrades.Where(upgrade => upgrade.Latest > upgrade.Current && IsGovernedBy(upgrade.Project, root))
            .GroupBy(upgrade => upgrade.Name, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.ToArray(), StringComparer.OrdinalIgnoreCase);

        var document = XDocument.Load(props, LoadOptions.PreserveWhitespace);
        var changed = false;
        foreach (var item in document.Descendants().Where(x => x.Name.LocalName == "PackageVersion"))
        {
            var name = (string?)item.Attribute("Include");
            var version = item.Attribute("Version");
            if (name == null || version == null || item.AncestorsAndSelf().Any(x => x.Attribute("Condition") != null)
                || !NuGetVersion.TryParse(version.Value, out var current) || !updates.TryGetValue(name, out var versions))
            {
                continue;
            }

            var latest = versions.Where(x => x.Current == current).Select(x => x.Latest).OrderByDescending(x => x).FirstOrDefault();
            if (latest == null)
            {
                continue;
            }

            log?.Invoke($"Updating central package {name} from {current} to {latest}");
            version.Value = latest.ToNormalizedString();
            changed = true;
        }

        if (changed)
        {
            Save(document, props);
        }
    }

    private static VersionRange UpgradedRange(VersionRange original, NuGetVersion latest) =>
        original is { HasUpperBound: true } && original.Satisfies(latest)
            ? new VersionRange(latest, true, original.MaxVersion, original.IsMaxInclusive)
            : new VersionRange(latest);

    private static CentralPinSet? CentralPins(string root)
    {
        var props = Path.Combine(root, "Directory.Packages.props");
        if (!File.Exists(props))
        {
            return null;
        }

        var names = XDocument.Load(props).Descendants().Where(x => x.Name.LocalName == "PackageVersion")
            .Select(x => (string?)x.Attribute("Include")).OfType<string>().Where(name => name.Length > 0);
        return new CentralPinSet(root, names);
    }

    // A nested central file takes precedence over the root file.
    private static bool IsGovernedBy(string project, string root)
    {
        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        var directory = Path.GetDirectoryName(Path.GetFullPath(project));
        while (directory != null && !string.Equals(directory, root, comparison))
        {
            if (File.Exists(Path.Combine(directory, "Directory.Packages.props")))
            {
                return false;
            }

            directory = Directory.GetParent(directory)?.FullName;
        }

        return directory != null;
    }

    private static void Require(RunStatus status, string action)
    {
        if (!status.IsSuccess)
        {
            throw new DependencyUpgradeException($"{action} failed (exit code {status.ExitCode}):{Environment.NewLine}{status.Output}{status.Errors}");
        }
    }

    private static void Save(XDocument document, string path)
    {
        var original = File.ReadAllBytes(path);
        using var input = new StreamReader(new MemoryStream(original), detectEncodingFromByteOrderMarks: true);
        input.ReadToEnd();
        var encoding = input.CurrentEncoding;
        if (encoding.CodePage == Encoding.UTF8.CodePage)
        {
            encoding = new UTF8Encoding(original.AsSpan().StartsWith(Encoding.UTF8.GetPreamble()));
        }

        using var output = new MemoryStream();
        using (var writer = XmlWriter.Create(output, new XmlWriterSettings
        {
            Encoding = encoding,
            OmitXmlDeclaration = document.Declaration == null,
            Indent = false,
            NewLineHandling = NewLineHandling.None
        }))
        {
            document.Save(writer);
        }

        File.WriteAllBytes(path, output.ToArray());
    }

    private sealed class CentralPinSet(string root, IEnumerable<string> names) : HashSet<string>(names, StringComparer.OrdinalIgnoreCase)
    {
        public string Root { get; } = root;
    }
}
