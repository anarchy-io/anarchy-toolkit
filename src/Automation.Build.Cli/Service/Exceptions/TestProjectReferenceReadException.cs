using Anarchy.Toolkit.Core.Exceptions;

namespace Anarchy.Toolkit.Automation.Build.Cli.Service.Exceptions;

/// <summary>Thrown when project references cannot be read from a test project file.</summary>
public sealed class TestProjectReferenceReadException(string projectPath, Exception innerException)
    : InvalidStateException($"Could not read project references from '{projectPath}'.", innerException)
{
    /// <summary>The project file whose references could not be read.</summary>
    public string ProjectPath { get; } = projectPath;
}
