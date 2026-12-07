using NuGet.Versioning;

namespace Anarchy.Toolkit.Automation.Core.Entity;

/// <summary>
/// A NuGet package of a solution with a newer version available, found by
/// <see cref="Service.DependencyUpgrader.FindOutdatedAsync"/>.
/// </summary>
/// <param name="Name">The package ID.</param>
/// <param name="Current">The lowest version currently resolved by the solution's projects.</param>
/// <param name="Latest">The version the package can be upgraded to, within the requested version lock.</param>
/// <param name="IsCentralTransitivePin">
/// Whether the package is only a transitive dependency pinned by a <c>PackageVersion</c> of the root
/// <c>Directory.Packages.props</c>; such a package is upgraded there instead of in the projects.
/// </param>
/// <param name="References">Where the package is referenced: one entry per project and target framework.</param>
public sealed record OutdatedPackage(
    string Name,
    NuGetVersion Current,
    NuGetVersion Latest,
    bool IsCentralTransitivePin,
    IReadOnlyList<OutdatedPackageReference> References);
