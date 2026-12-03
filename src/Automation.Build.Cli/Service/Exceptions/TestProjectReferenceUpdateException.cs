using Anarchy.Toolkit.Core.Exceptions;

namespace Anarchy.Toolkit.Automation.Build.Cli.Service.Exceptions;

/// <summary>Thrown when a project reference cannot be added to a test project file.</summary>
public sealed class TestProjectReferenceUpdateException(string projectPath, Exception innerException)
    : InvalidStateException($"Could not add a project reference to '{projectPath}'.", innerException)
{
    /// <summary>The project file whose references could not be updated.</summary>
    public string ProjectPath { get; } = projectPath;
}
