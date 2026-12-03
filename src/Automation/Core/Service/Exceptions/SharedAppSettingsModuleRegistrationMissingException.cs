using Anarchy.Toolkit.Core.Exceptions;

namespace Anarchy.Toolkit.Automation.Core.Service.Exceptions;

/// <summary>Thrown when shared <c>ModuleAppSettings</c> does not register the auth settings capability.</summary>
/// <param name="path">The existing <c>ModuleAppSettings</c> file.</param>
public sealed class SharedAppSettingsModuleRegistrationMissingException(string path)
    : InvalidStateException($"Cannot scaffold shared auth because {path} does not register IAuthServiceAppSettings; no shared settings files were changed.")
{
    /// <summary>The existing <c>ModuleAppSettings</c> file.</summary>
    public string Path { get; } = path;
}
