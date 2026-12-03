using Anarchy.Toolkit.Core.Exceptions;

namespace Anarchy.Toolkit.Automation.Build.Cli.Service.Exceptions;

/// <summary>Thrown when <c>--for</c> needs a common test project that does not exist.</summary>
public sealed class CommonTestProjectNotFoundException(string projectPath)
    : NotFoundException($"Common test project '{projectPath}' must already exist when using --for.")
{
    /// <summary>The required common test project path.</summary>
    public string ProjectPath { get; } = projectPath;
}
