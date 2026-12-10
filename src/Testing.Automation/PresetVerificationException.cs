namespace Anarchy.Toolkit.Testing.Automation;

/// <summary>A step or base assertion of a preset verification run failed.</summary>
public sealed class PresetVerificationException : Exception
{
    /// <summary>Creates the exception with its message.</summary>
    public PresetVerificationException(string message) : base(message)
    {
    }

    /// <summary>Creates the exception with its message and cause.</summary>
    public PresetVerificationException(string message, Exception innerException) : base(message, innerException)
    {
    }
}
