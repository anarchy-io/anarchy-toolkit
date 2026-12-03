using Anarchy.Toolkit.Core.Exceptions;

namespace Anarchy.Toolkit.Automation.Build.Cli.Service.Exceptions;

/// <summary>Thrown when the requested source project path does not name a <c>.csproj</c> file.</summary>
public sealed class InvalidSourceProjectExtensionException(string sourceProjectPath)
    : InvalidFormatException($"Source project '{sourceProjectPath}' must be a .csproj file.")
{
    /// <summary>The rejected source project path.</summary>
    public string SourceProjectPath { get; } = sourceProjectPath;
}
