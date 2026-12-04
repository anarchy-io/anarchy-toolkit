using Anarchy.Toolkit.Core.Exceptions;

namespace Anarchy.Toolkit.Automation.Core.Service.Exceptions;

/// <summary>Thrown when the toolkit was built without the version of a linting analyzer it installs.</summary>
public sealed class LintingPackageVersionMissingException(string package)
    : InvalidStateException($"The toolkit does not contain a version for the linting analyzer '{package}'.")
{
    /// <summary>The package whose embedded version is missing.</summary>
    public string Package { get; } = package;
}
