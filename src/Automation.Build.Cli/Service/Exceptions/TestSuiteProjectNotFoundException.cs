using Anarchy.Toolkit.Core.Exceptions;

namespace Anarchy.Toolkit.Automation.Build.Cli.Service.Exceptions;

/// <summary>Thrown when <c>--for</c> is used without an existing test-kind project.</summary>
public sealed class TestSuiteProjectNotFoundException(string projectPath)
    : NotFoundException($"Test project '{projectPath}' must already exist when using --for.")
{
    /// <summary>The required test-kind project path.</summary>
    public string ProjectPath { get; } = projectPath;
}
