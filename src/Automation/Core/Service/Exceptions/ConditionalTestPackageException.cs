using Anarchy.Toolkit.Core.Exceptions;

namespace Anarchy.Toolkit.Automation.Core.Service.Exceptions;

/// <summary>Thrown when a conditional package reference prevents safe test dependency wiring.</summary>
public sealed class ConditionalTestPackageException(string project, string package)
    : InvalidStateException($"Cannot safely wire DI tests in {project}: the {package} package reference is conditional.")
{
    /// <summary>The test project path.</summary>
    public string Project { get; } = project;
    /// <summary>The conditionally referenced package.</summary>
    public string Package { get; } = package;
}
