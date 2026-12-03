using Anarchy.Toolkit.Core.Exceptions;

namespace Anarchy.Toolkit.Automation.Core.Service.Exceptions;

/// <summary>Thrown when shared <c>ModuleAppSettings</c> cannot conditionally register a later auth capability.</summary>
/// <param name="path">The existing <c>ModuleAppSettings</c> file.</param>
public sealed class SharedAppSettingsModuleRegistrationNotConditionalException(string path)
    : InvalidStateException($"Cannot scaffold shared auth because {path} does not conditionally register IAuthServiceAppSettings; no shared settings files were changed.")
{
    /// <summary>The existing <c>ModuleAppSettings</c> file.</summary>
    public string Path { get; } = path;
}
