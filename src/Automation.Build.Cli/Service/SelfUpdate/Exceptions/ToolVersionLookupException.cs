using Anarchy.Toolkit.Core.Exceptions;

namespace Anarchy.Toolkit.Automation.Build.Cli.Service.SelfUpdate.Exceptions;

/// <summary>Thrown when no NuGet source could be queried for the tool's versions.</summary>
/// <param name="packageId">The package that was looked up.</param>
/// <param name="innerException">The failure of the first source, if any.</param>
public sealed class ToolVersionLookupException(string packageId, Exception? innerException = null)
    : ExternalDependencyException(
        innerException is null
            ? $"No enabled NuGet source could be queried for '{packageId}'."
            : $"No NuGet source could be queried for '{packageId}': {innerException.Message}",
        innerException)
{
    /// <summary>The package that was looked up.</summary>
    public string PackageId { get; } = packageId;
}
