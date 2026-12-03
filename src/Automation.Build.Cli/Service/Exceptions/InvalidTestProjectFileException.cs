using Anarchy.Toolkit.Core.Exceptions;

namespace Anarchy.Toolkit.Automation.Build.Cli.Service.Exceptions;

/// <summary>Thrown when a test project file is not valid MSBuild XML.</summary>
public sealed class InvalidTestProjectFileException(string projectPath, Exception? innerException = null)
    : InvalidFormatException($"Test project file '{projectPath}' is not valid MSBuild XML.", innerException)
{
    /// <summary>The invalid project file path.</summary>
    public string ProjectPath { get; } = projectPath;
}
