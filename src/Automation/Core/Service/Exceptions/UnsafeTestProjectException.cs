using Anarchy.Toolkit.Core.Exceptions;

namespace Anarchy.Toolkit.Automation.Core.Service.Exceptions;

/// <summary>Thrown when a test project cannot be safely updated.</summary>
public sealed class UnsafeTestProjectException(string project, Exception? innerException = null) : InvalidStateException($"Cannot safely update test project {project}.", innerException)
{
    /// <summary>The test project path.</summary>
    public string Project { get; } = project;
}
