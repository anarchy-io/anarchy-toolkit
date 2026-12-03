using Anarchy.Toolkit.Core.Exceptions;

namespace Anarchy.Toolkit.Automation.Build.Cli.Service.Exceptions;

/// <summary>Thrown when the requested source project does not exist.</summary>
public sealed class SourceProjectNotFoundException(string sourceProjectPath)
    : NotFoundException($"Source project '{sourceProjectPath}' does not exist.")
{
    /// <summary>The missing source project path.</summary>
    public string SourceProjectPath { get; } = sourceProjectPath;
}
