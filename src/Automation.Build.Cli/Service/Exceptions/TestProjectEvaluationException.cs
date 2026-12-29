using Anarchy.Toolkit.Core.Exceptions;

namespace Anarchy.Toolkit.Automation.Build.Cli.Service.Exceptions;

/// <summary>Thrown when MSBuild cannot evaluate a new test project with the solution's shared props and targets.</summary>
public sealed class TestProjectEvaluationException(string projectPath, string output)
    : InvalidFormatException($"MSBuild could not evaluate the test project '{projectPath}':\n{output.Trim()}")
{
    /// <summary>The project file path.</summary>
    public string ProjectPath { get; } = projectPath;
}
