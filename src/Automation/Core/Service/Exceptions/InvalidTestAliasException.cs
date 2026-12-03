using Anarchy.Toolkit.Core.Exceptions;

namespace Anarchy.Toolkit.Automation.Core.Service.Exceptions;

/// <summary>Thrown when a configured test alias cannot name a project.</summary>
public sealed class InvalidTestAliasException(string alias) : InvalidStateException($"Invalid test-kind alias '{alias}'.")
{
    /// <summary>The invalid alias.</summary>
    public string Alias { get; } = alias;
}
