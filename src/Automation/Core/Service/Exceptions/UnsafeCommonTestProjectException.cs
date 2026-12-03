using Anarchy.Toolkit.Core.Exceptions;

namespace Anarchy.Toolkit.Automation.Core.Service.Exceptions;

/// <summary>Thrown when the configured common test project resolves outside its solution.</summary>
public sealed class UnsafeCommonTestProjectException(string project)
    : InvalidStateException($"Common test project '{project}' must stay inside the solution.")
{
    /// <summary>The rejected common test project path.</summary>
    public string Project { get; } = project;
}
