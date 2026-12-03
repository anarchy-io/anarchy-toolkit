using Anarchy.Toolkit.Core.Exceptions;

namespace Anarchy.Toolkit.Automation.Core.Service.Exceptions;

/// <summary>Thrown when the toolkit was built without a generated test dependency version.</summary>
public sealed class GeneratedTestPackageVersionMissingException(string package)
    : InvalidStateException($"The toolkit does not contain a version for the generated test dependency '{package}'.")
{
    /// <summary>The package whose embedded version is missing.</summary>
    public string Package { get; } = package;
}
