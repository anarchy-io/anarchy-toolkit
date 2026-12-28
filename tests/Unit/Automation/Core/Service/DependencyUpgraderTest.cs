using Anarchy.Toolkit.Automation.Core.Entity;
using Anarchy.Toolkit.Automation.Core.Service;
using Anarchy.Toolkit.Automation.Core.Service.Exceptions;
using AwesomeAssertions;
using DotNetOutdated.Core;
using DotNetOutdated.Core.Models;
using DotNetOutdated.Core.Services;
using NuGet.Frameworks;
using NuGet.Versioning;

namespace Anarchy.Toolkit.Tests.Unit.Automation.Core.Service;

public sealed class DependencyUpgraderTest : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("dependency-upgrader-").FullName;

    public void Dispose() => Directory.Delete(_root, true);

    [Fact]
    public async Task FindOutdatedAsync_ListsDirectAndCentralTransitivePinsOnly()
    {
        File.WriteAllText(Path.Combine(_root, "Directory.Packages.props"),
            "<Project><ItemGroup><PackageVersion Include=\"Direct\" Version=\"1.0.0\" /><PackageVersion Include=\"Pinned\" Version=\"1.0.0\" /></ItemGroup></Project>");
        var fake = new Fakes(Project(
            Dependency("Direct", "1.0.0"),
            Dependency("Pinned", "1.0.0", transitive: true),
            Dependency("Unpinned", "1.0.0", transitive: true),
            Dependency("Implicit", "1.0.0", autoReferenced: true),
            Dependency("Current", "2.0.0")));

        var outdated = await fake.Upgrader.FindOutdatedAsync(Path.Combine(_root, "test.sln"), new OutdatedPackageQuery(),
            TestContext.Current.CancellationToken);

        outdated.Select(package => (package.Name, package.Latest.ToString(), package.IsCentralTransitivePin))
            .Should().Equal(("Direct", "2.0.0", false), ("Pinned", "2.0.0", true));
        fake.Restored.Should().ContainSingle();
    }

    [Fact]
    public async Task FindOutdatedAsync_HonoursTheIncludeFilterAndVersionLock()
    {
        var fake = new Fakes(Project(Dependency("Anarchy.Toolkit.Runtime", "1.0.0"), Dependency("Other", "1.0.0")));

        var outdated = await fake.Upgrader.FindOutdatedAsync(Path.Combine(_root, "test.sln"), new OutdatedPackageQuery
        {
            VersionLock = DependencyVersionLock.None,
            Include = name => name.StartsWith("Anarchy.Toolkit.", StringComparison.Ordinal)
        }, TestContext.Current.CancellationToken);

        outdated.Select(package => package.Name).Should().Equal("Anarchy.Toolkit.Runtime");
        fake.Locks.Should().AllBeEquivalentTo(VersionLock.None);
    }

    [Fact]
    public async Task FindOutdatedAsync_WhenAlreadyCanceled_DoesNotRestore()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var fake = new Fakes();

        Func<Task> find = () => fake.Upgrader.FindOutdatedAsync(Path.Combine(_root, "test.sln"), new OutdatedPackageQuery(), cancellation.Token);

        await find.Should().ThrowAsync<OperationCanceledException>();
        fake.Restored.Should().BeEmpty();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FindOutdatedAsync_WhenCanceledDuringLookup_DoesNotReturnResultsOrStartLaterLookups(bool multiple)
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var project = multiple ? Project(Dependency("First", "1.0.0"), Dependency("Second", "1.0.0")) : Project(Dependency("First", "1.0.0"));
        var fake = new Fakes(project) { OnLookup = cancellation.Cancel };

        Func<Task> find = () => fake.Upgrader.FindOutdatedAsync(Path.Combine(_root, "test.sln"), new OutdatedPackageQuery(), cancellation.Token);

        await find.Should().ThrowAsync<OperationCanceledException>();
        fake.Locks.Should().ContainSingle();
    }

    [Fact]
    public void Upgrade_UpdatesPinsAndReferencesThenRestores()
    {
        var props = Path.Combine(_root, "Directory.Packages.props");
        File.WriteAllText(props, "<Project><ItemGroup><PackageVersion Include=\"Pinned\" Version=\"1.0.0\" /></ItemGroup></Project>");
        var fake = new Fakes();
        var project = Path.Combine(_root, "test.csproj");

        fake.Upgrader.Upgrade(Path.Combine(_root, "test.sln"), [
            Outdated("Pinned", project, pin: true, range: "1.0.0"),
            Outdated("Ranged", project, pin: false, range: "[1.0.0, 3.0.0)")
        ], _ => { });

        File.ReadAllText(props).Should().Contain("Include=\"Pinned\" Version=\"2.0.0\"");
        fake.Added.Should().Equal(("Ranged", "[2.0.0, 3.0.0)"));
        fake.Restored.Should().ContainSingle();
    }

    [Fact]
    public void Upgrade_ThrowsWhenTheRestoreFails()
    {
        var fake = new Fakes { RestoreExitCode = 7 };

        ((Action)(() => fake.Upgrader.Upgrade(Path.Combine(_root, "test.sln"), [], _ => { })))
            .Should().Throw<DependencyUpgradeException>().WithMessage("*exit code 7*");
    }

    [Fact]
    public void UpdateCentralVersions_SkipsRangesConditionsAndNestedProjects()
    {
        var props = Path.Combine(_root, "Directory.Packages.props");
        File.WriteAllText(props, """
                                 <Project><ItemGroup>
                                   <PackageVersion Include="Core" Version="1.0.0" />
                                   <PackageVersion Include="Pinned" Version="[1.0.0]" />
                                   <PackageVersion Include="Conditional" Version="1.0.0" Condition="'a' == 'b'" />
                                   <PackageVersion Include="NestedOnly" Version="1.0.0" />
                                 </ItemGroup></Project>
                                 """);
        var nested = Path.Combine(_root, "nested");
        Directory.CreateDirectory(nested);
        File.WriteAllText(Path.Combine(nested, "Directory.Packages.props"), "<Project />");
        var v1 = NuGetVersion.Parse("1.0.0");
        var v2 = NuGetVersion.Parse("1.1.0");
        (string, string, NuGetVersion, NuGetVersion)[] upgrades = [
            (Path.Combine(_root, "test.csproj"), "Core", v1, v2),
            (Path.Combine(_root, "test.csproj"), "Pinned", v1, v2),
            (Path.Combine(_root, "test.csproj"), "Conditional", v1, v2),
            (Path.Combine(nested, "test.csproj"), "NestedOnly", v1, v2)
        ];

        DependencyUpgrader.UpdateCentralVersions(props, upgrades);

        var result = File.ReadAllText(props);
        result.Should().Contain("Include=\"Core\" Version=\"1.1.0\"")
            .And.Contain("Include=\"Pinned\" Version=\"[1.0.0]\"")
            .And.Contain("Include=\"Conditional\" Version=\"1.0.0\"")
            .And.Contain("Include=\"NestedOnly\" Version=\"1.0.0\"")
            .And.NotContain("<?xml");
        DependencyUpgrader.UpdateCentralVersions(props, upgrades);
        File.ReadAllText(props).Should().Be(result);
    }

    private Project Project(params Dependency[] dependencies)
    {
        var project = new Project("test", Path.Combine(_root, "test.csproj"), [new Uri("https://api.nuget.org/v3/index.json")], NuGetVersion.Parse("1.0.0"));
        var framework = new TargetFramework(NuGetFramework.Parse("net10.0"));
        foreach (var dependency in dependencies)
        {
            framework.Dependencies.Add(dependency.Name, dependency);
        }

        project.TargetFrameworks.Add(framework);
        return project;
    }

    private static Dependency Dependency(string name, string version, bool transitive = false, bool autoReferenced = false) =>
        new(name, VersionRange.Parse(version), NuGetVersion.Parse(version), autoReferenced, transitive, false);

    private static OutdatedPackage Outdated(string name, string project, bool pin, string range) =>
        new(name, NuGetVersion.Parse("1.0.0"), NuGetVersion.Parse("2.0.0"), pin,
            [new OutdatedPackageReference(project, "net10.0", VersionRange.Parse(range), NuGetVersion.Parse("1.0.0"))]);

    private sealed class Fakes(params Project[] projects) : IProjectAnalysisService, INuGetPackageResolutionService, IDotNetPackageService, IDotNetRestoreService
    {
        public List<string> Restored { get; } = [];
        public List<VersionLock> Locks { get; } = [];
        public List<(string Name, string Range)> Added { get; } = [];
        public int RestoreExitCode { get; init; }
        public Action? OnLookup { get; init; }
        public DependencyUpgrader Upgrader => new(this, this, this, this);

        public Task<List<Project>> AnalyzeProjectAsync(string projectPath, bool runRestore, bool includeTransitiveDependencies, int transitiveDepth, string runtime) =>
            Task.FromResult(projects.ToList());

        public Task<NuGetVersion> ResolvePackageVersions(string packageName, NuGetVersion referencedVersion, IEnumerable<Uri> sources,
            VersionRange currentVersionRange, VersionLock versionLock, PrereleaseReporting prerelease, string prereleaseLabel,
            NuGetFramework targetFrameworkName, string projectFilePath, bool isDevelopmentDependency)
        {
            lock (Locks)
            {
                Locks.Add(versionLock);
            }

            OnLookup?.Invoke();
            return Task.FromResult(NuGetVersion.Parse("2.0.0"));
        }

        public Task<NuGetVersion> ResolvePackageVersions(string packageName, NuGetVersion referencedVersion, IEnumerable<Uri> sources,
            VersionRange currentVersionRange, VersionLock versionLock, PrereleaseReporting prerelease, string prereleaseLabel,
            NuGetFramework targetFrameworkName, string projectFilePath, bool isDevelopmentDependency, int olderThanDays, bool ignoreFailedSources) =>
            ResolvePackageVersions(packageName, referencedVersion, sources, currentVersionRange, versionLock, prerelease, prereleaseLabel,
                targetFrameworkName, projectFilePath, isDevelopmentDependency);

        public RunStatus AddPackage(string projectPath, string packageName, string frameworkName, NuGetVersion version) =>
            AddPackage(projectPath, packageName, frameworkName, new VersionRange(version), false, false);

        public RunStatus AddPackage(string projectPath, string packageName, string frameworkName, NuGetVersion version, bool noRestore, bool ignoreFailedSources) =>
            AddPackage(projectPath, packageName, frameworkName, new VersionRange(version), noRestore, ignoreFailedSources);

        public RunStatus AddPackage(string projectPath, string packageName, string frameworkName, VersionRange versionRange, bool noRestore, bool ignoreFailedSources)
        {
            Added.Add((packageName, versionRange.ToString()));
            return new RunStatus("", "", 0);
        }

        public RunStatus RemovePackage(string projectPath, string packageName) => new("", "", 0);

        public RunStatus Restore(string projectPath)
        {
            Restored.Add(projectPath);
            return new RunStatus("", "", RestoreExitCode);
        }
    }
}
