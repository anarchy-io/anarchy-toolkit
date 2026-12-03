using Anarchy.Toolkit.Core.Exceptions;

namespace Anarchy.Toolkit.Automation.Core.Service.Exceptions;

/// <summary>Thrown when the path for the additive shared auth settings file is already occupied.</summary>
/// <param name="path">The existing file path.</param>
public sealed class SharedAuthSettingsFileConflictException(string path)
    : InvalidStateException($"Cannot scaffold shared auth settings because {path} already exists; it will not be overwritten.")
{
    /// <summary>The existing file path.</summary>
    public string Path { get; } = path;
}
