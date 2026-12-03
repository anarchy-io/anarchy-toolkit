using Anarchy.Toolkit.Core.Exceptions;

namespace Anarchy.Toolkit.Automation.Core.Service.Exceptions;

/// <summary>Thrown when the configured common test project name cannot name a project directory.</summary>
public sealed class InvalidCommonTestProjectNameException(string name)
    : InvalidStateException($"tests.commonProject '{name}' cannot name the common test project.")
{
    /// <summary>The rejected common test project name.</summary>
    public string Name { get; } = name;
}
