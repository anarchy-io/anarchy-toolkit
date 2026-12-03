using Anarchy.Toolkit.Core.Exceptions;

namespace Anarchy.Toolkit.Automation.Build.Cli.Service.Exceptions;

/// <summary>Thrown when a generated test path would escape its allowed solution or test-project directory.</summary>
public sealed class TestProjectPathOutsideRootException(string path, string allowedRoot)
    : InvalidArgumentException($"Test path '{path}' must stay inside '{allowedRoot}'.", nameof(path))
{
    /// <summary>The rejected generated path.</summary>
    public string RejectedPath { get; } = path;

    /// <summary>The directory the generated path must remain within.</summary>
    public string AllowedRoot { get; } = allowedRoot;
}
