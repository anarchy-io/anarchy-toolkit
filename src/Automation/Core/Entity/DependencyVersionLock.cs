namespace Anarchy.Toolkit.Automation.Core.Entity;

/// <summary>
/// How far <see cref="Service.DependencyUpgrader"/> may upgrade a package.
/// </summary>
public enum DependencyVersionLock
{
    /// <summary>Any newer version, including a new major version.</summary>
    None,

    /// <summary>Keep the major version: minor and patch upgrades only.</summary>
    Major,

    /// <summary>Keep the major and minor versions: patch upgrades only.</summary>
    Minor
}
