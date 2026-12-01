using Anarchy.Toolkit.Automation.Build.Extensions.Solutions;
using Anarchy.Toolkit.Automation.Core.Entity;
using Anarchy.Toolkit.Automation.Core.Service;
using Fallout.Common;
using Serilog;

namespace Anarchy.Toolkit.Automation.Build.Component;

/// <summary>
/// Checks a package monorepo's package-name hierarchy on top of its layering: within a layer, a package may only
/// reference its name ancestors (<c>Core.Health</c> may reference <c>Core</c>, not <c>Core.Events</c>), unless the pair
/// is in <see cref="AllowedPackageReferences"/> with a reason. See <see cref="PackageHierarchyTasks"/> for the rules.
/// </summary>
/// <remarks>
/// Meant for solutions that publish their projects as packages (the <c>packages</c> bootstrap layout), where the
/// projects are named after their package IDs; application solutions have no use for it.
/// </remarks>
/// <example>
/// <code language="csharp">
/// IReadOnlyCollection&lt;AllowedPackageReference&gt; IPackageHierarchyBuild.AllowedPackageReferences =>
/// [
///     new("Core.Events", "Core.Telemetry", "event publishing records telemetry"),
/// ];
/// </code>
/// </example>
public interface IPackageHierarchyBuild : ILayeringBuild
{
    /// <summary>
    /// The same-layer references across package families the solution accepts, each with its reason; none by default.
    /// An entry that no longer matches such a reference is stale and fails the check.
    /// </summary>
    IReadOnlyCollection<AllowedPackageReference> AllowedPackageReferences => [];

    /// <summary>
    /// Checks the package-name hierarchy, logging every violation and failing the build when there is any.
    /// </summary>
    Target CheckPackageHierarchy => d => d
        .Description("Verifies the package hierarchy: same-layer references only to name ancestors or allowed pairs")
        .TryDependsOn<ILayeringBuild>(x => x.CheckLayering)
        .Executes(() => {
            var layout = Layering;
            var solutionProjects = Solution.ToProjectInfos(RelativePath);
            var projects = LayeringTasks.Collect(solutionProjects.Keys, info => GetLayer(solutionProjects[info], layout));
            var violations = PackageHierarchyTasks.Check(projects, layout.Layers, AllowedPackageReferences);

            if (violations.Count > 0)
            {
                foreach (var violation in violations)
                {
                    Log.Error("{Violation}", violation);
                }

                Assert.Fail($"{violations.Count} package hierarchy violations");
            }

            Log.Information("Package hierarchy OK across {Projects} projects ({Allowed} allowed cross-family references)",
                projects.Count, AllowedPackageReferences.Count);
        });
}
