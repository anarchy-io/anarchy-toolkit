using Anarchy.Toolkit.Core.Exceptions;

namespace Anarchy.Toolkit.Automation.Core.Service.Exceptions;

/// <summary>Thrown when shared <c>AppSettings</c> cannot be extended through a partial declaration.</summary>
/// <param name="path">The existing <c>AppSettings</c> file.</param>
public sealed class SharedAppSettingsNotPartialException(string path)
    : InvalidStateException($"Cannot scaffold shared auth settings because {path} is not partial; no shared settings files were changed.")
{
    /// <summary>The existing <c>AppSettings</c> file.</summary>
    public string Path { get; } = path;
}
