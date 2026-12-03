using Anarchy.Toolkit.Core.Exceptions;

namespace Anarchy.Toolkit.Automation.Build.Cli.Service.Exceptions;

/// <summary>Thrown when a new common test project has no application or library project to reference.</summary>
public sealed class CommonMainProjectNotFoundException()
    : InvalidStateException("Could not find a main application or library project to reference from tests/Common.");
