using Anarchy.Toolkit.Core.Exceptions;

namespace Anarchy.Toolkit.Automation.Build.Cli.Service.Exceptions;

/// <summary>Thrown when a source project name cannot form safe mirror-folder segments.</summary>
public sealed class UnsafeSourceProjectNameException(string projectName)
    : InvalidArgumentException($"Source project name '{projectName}' cannot be mapped to a safe test folder.", nameof(projectName))
{
    /// <summary>The rejected source project name.</summary>
    public string ProjectName { get; } = projectName;
}
