using Anarchy.Toolkit.Automation.Core.Entity;
using Anarchy.Toolkit.Core.Exceptions;

namespace Anarchy.Toolkit.Automation.Core.Service.Exceptions;

/// <summary>Thrown when a layout preset receives an undefined layering mode.</summary>
public sealed class InvalidLayeringModeException(LayeringMode mode)
    : InvalidArgumentException($"Layering mode '{mode}' is not supported.", nameof(mode))
{
    /// <summary>The unsupported layering mode.</summary>
    public LayeringMode Mode { get; } = mode;
}
