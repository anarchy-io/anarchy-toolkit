using NuGet.Versioning;

namespace Anarchy.Toolkit.Automation.Core.Entity;

/// <summary>
/// One project and target framework referencing an <see cref="OutdatedPackage"/>.
/// </summary>
/// <param name="ProjectPath">The full path of the project file.</param>
/// <param name="Framework">The target framework's short folder name, such as <c>net10.0</c>.</param>
/// <param name="VersionRange">The version range the project declares, or the dependency range for a transitive package.</param>
/// <param name="Resolved">The version restore resolved for this project and framework.</param>
public sealed record OutdatedPackageReference(string ProjectPath, string Framework, VersionRange VersionRange, NuGetVersion Resolved);
