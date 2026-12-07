namespace Anarchy.Toolkit.Automation.Core.Entity;

/// <summary>
/// Which outdated packages <see cref="Service.DependencyUpgrader.FindOutdatedAsync"/> looks for.
/// </summary>
public sealed record OutdatedPackageQuery
{
    /// <summary>How far packages may be upgraded; <see cref="DependencyVersionLock.Major"/> by default.</summary>
    public DependencyVersionLock VersionLock { get; init; } = DependencyVersionLock.Major;

    /// <summary>Which package IDs to consider; <see langword="null"/> for every package.</summary>
    public Func<string, bool>? Include { get; init; }

    /// <summary>
    /// Whether transitive packages pinned in the root <c>Directory.Packages.props</c> are considered too;
    /// <see langword="true"/> by default.
    /// </summary>
    public bool IncludeCentralTransitivePins { get; init; } = true;
}
