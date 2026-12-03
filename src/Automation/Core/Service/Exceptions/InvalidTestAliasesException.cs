using Anarchy.Toolkit.Core.Exceptions;

namespace Anarchy.Toolkit.Automation.Core.Service.Exceptions;

/// <summary>Thrown when the configured test aliases are not an array.</summary>
public sealed class InvalidTestAliasesException() : InvalidStateException("TestKindAliases must be an array of Kind=Alias strings.");
