namespace Anarchy.Toolkit.Testing.Automation;

/// <summary>A step or base assertion of a preset acceptance run failed.</summary>
public sealed class PresetAcceptanceException : Exception
{
    /// <summary>Creates the exception with its message.</summary>
    public PresetAcceptanceException(string message) : base(message)
    {
    }

    /// <summary>Creates the exception with its message and cause.</summary>
    public PresetAcceptanceException(string message, Exception innerException) : base(message, innerException)
    {
    }
}
