using Anarchy.Toolkit.Core.Exceptions;

namespace Anarchy.Toolkit.Automation.Core.Service.Exceptions;

/// <summary>Thrown when a DI test destination escapes the solution.</summary>
public sealed class UnsafeTestDestinationException(string path)
    : InvalidStateException($"DI test destination '{path}' must stay inside the solution.")
{
    /// <summary>The unsafe path.</summary>
    public string Path { get; } = path;
}
