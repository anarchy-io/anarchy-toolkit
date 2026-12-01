using Anarchy.Toolkit.Automation.Build.Component;
using Anarchy.Toolkit.Automation.Build.Core.Entity.Build;
using Anarchy.Toolkit.Automation.Build.Extensions.Common;
using Anarchy.Toolkit.Automation.Core.Entity;
using Fallout.Common.CI;
using Fallout.Common.Tools.DotNet;

namespace Anarchy.Toolkit.Build;

/// <summary>
/// The toolkit's build: the standard targets come from <see cref="IStandardBuild"/>
/// (<c>src/Automation.Build</c>).
/// </summary>
[ShutdownDotNetAfterServerBuild]
[DotNetVerbosityMapping]
internal sealed partial class Build : AnarchyBuild, INuGetBuild, IDependencyMapBuild, ILayeringBuild,
                                      IDependencyUpgradeBuild, IGitHooksBuild, ITestEnvironmentBuild, IMockServerBuild,
                                      IApiReferenceBuild, IAgentSkillsBuild, IPackageHierarchyBuild
{
    /// <summary>The toolkit ships packages only; nothing is deployed.</summary>
    public IReadOnlyCollection<Artifact> Artifacts => [];

    /// <summary>The toolkit's accepted exceptions to its package-name hierarchy.</summary>
    IReadOnlyCollection<AllowedPackageReference> IPackageHierarchyBuild.AllowedPackageReferences => PackageHierarchy.AllowedReferences;

    public static int Main() => Execute<Build>(x => x.As<IDefaultBuild>()
        .Clean);
}
