using Anarchy.Toolkit.Core.Exceptions;

namespace Anarchy.Toolkit.Automation.Core.Service.Exceptions;

/// <summary>Thrown when an existing test project property prevents generated tests from running.</summary>
public sealed class IncompatibleTestProjectPropertyException(string project, string property, string value)
    : InvalidStateException($"Cannot generate DI tests in {project}: {property} is already set to '{value}'.")
{
    /// <summary>The test project path.</summary>
    public string Project { get; } = project;
    /// <summary>The incompatible property.</summary>
    public string Property { get; } = property;
    /// <summary>The property's existing value.</summary>
    public string Value { get; } = value;
}
