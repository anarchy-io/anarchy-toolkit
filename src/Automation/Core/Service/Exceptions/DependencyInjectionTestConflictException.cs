using Anarchy.Toolkit.Core.Exceptions;

namespace Anarchy.Toolkit.Automation.Core.Service.Exceptions;

/// <summary>Thrown when a generated DI test would replace an existing file.</summary>
public sealed class DependencyInjectionTestConflictException(string path) : InvalidStateException($"Cannot generate DI test: {path} already exists.")
{
    /// <summary>The conflicting path.</summary>
    public string Path { get; } = path;
}
