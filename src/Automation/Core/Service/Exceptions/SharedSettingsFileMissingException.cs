using Anarchy.Toolkit.Core.Exceptions;

namespace Anarchy.Toolkit.Automation.Core.Service.Exceptions;

/// <summary>Thrown when a shared settings file required to scaffold an application is missing.</summary>
/// <param name="path">The missing shared settings file.</param>
public sealed class SharedSettingsFileMissingException(string path)
    : InvalidStateException($"Shared settings are missing {path}.")
{
    /// <summary>The missing file path.</summary>
    public string Path { get; } = path;
}
