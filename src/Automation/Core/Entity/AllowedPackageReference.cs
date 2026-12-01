namespace Anarchy.Toolkit.Automation.Core.Entity;

/// <summary>
/// A same-layer project reference outside the package's name ancestors that a package monorepo accepts on purpose
/// (see <see cref="Anarchy.Toolkit.Automation.Core.Service.PackageHierarchyTasks"/>).
/// </summary>
/// <param name="From">The referencing project.</param>
/// <param name="To">The referenced project.</param>
/// <param name="Reason">Why the packages share code across families.</param>
public sealed record AllowedPackageReference(string From, string To, string Reason);
