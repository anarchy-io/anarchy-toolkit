using Anarchy.Toolkit.Core.Exceptions;

namespace Anarchy.Toolkit.Automation.Build.Cli.Service.Exceptions;

/// <summary>Thrown when a source project path does not resolve inside the solution's <c>src</c> directory.</summary>
public sealed class SourceProjectOutsideSrcException(string sourceProjectPath)
    : InvalidArgumentException($"Source project '{sourceProjectPath}' must resolve inside the solution's src directory.", nameof(sourceProjectPath))
{
    /// <summary>The rejected source project path.</summary>
    public string SourceProjectPath { get; } = sourceProjectPath;
}
