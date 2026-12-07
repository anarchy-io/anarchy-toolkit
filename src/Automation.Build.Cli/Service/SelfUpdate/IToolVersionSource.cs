using NuGet.Versioning;

namespace Anarchy.Toolkit.Automation.Build.Cli.Service.SelfUpdate;

/// <summary>Finds the latest published version of a package.</summary>
public interface IToolVersionSource
{
    /// <summary>Returns the highest version of <paramref name="packageId"/> available.</summary>
    /// <param name="packageId">The package to look up.</param>
    /// <param name="includePrerelease">Whether prerelease versions are considered.</param>
    /// <param name="cancellationToken">Cancels the lookup.</param>
    /// <returns>The latest version, or <c>null</c> when the package is not found anywhere.</returns>
    Task<NuGetVersion?> GetLatestVersionAsync(string packageId, bool includePrerelease, CancellationToken cancellationToken);
}
