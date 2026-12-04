using Anarchy.Toolkit.Core.Exceptions;

namespace Anarchy.Toolkit.Automation.Core.Service.Exceptions;

/// <summary>
/// Thrown when a command-line application asks for an option that needs a web host: a container or a Lambda handler.
/// </summary>
public sealed class UnsupportedCliApplicationOptionException(string option)
    : InvalidStateException($"A CLI application has no web host or health endpoint, so it cannot have a {option} entry point.")
{
    /// <summary>The unsupported option, e.g. <c>container</c>.</summary>
    public string Option { get; } = option;
}
