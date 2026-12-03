using Anarchy.Toolkit.Core.Exceptions;

namespace Anarchy.Toolkit.Automation.Core.Service.Exceptions;

/// <summary>Thrown when a test project already uses a different test framework.</summary>
public sealed class IncompatibleTestFrameworkException(string project)
    : InvalidStateException($"Cannot add xUnit v3 DI tests to {project}: another test framework is already referenced.")
{
    /// <summary>The test project path.</summary>
    public string Project { get; } = project;
}
