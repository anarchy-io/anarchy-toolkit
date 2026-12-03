using Anarchy.Toolkit.Core.Exceptions;

namespace Anarchy.Toolkit.Automation.Core.Service.Exceptions;

/// <summary>Thrown when the configured test root cannot be used safely.</summary>
public sealed class InvalidTestRootException(string root) : InvalidStateException($"TestsRoot '{root}' must be a non-empty path inside the solution.")
{
    /// <summary>The configured test root.</summary>
    public string Root { get; } = root;
}
