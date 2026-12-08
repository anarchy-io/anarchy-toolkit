namespace Anarchy.Toolkit.Testing.Fake.Environment;

/// <summary>
/// Temporarily sets an environment variable for the current process and restores its previous value when disposed.
/// </summary>
/// <remarks>
/// Process environment variables are shared state. Tests that use this context should not run in parallel with other
/// tests that read or change the same environment variables.
/// </remarks>
public sealed class EnvironmentVariableContext : IDisposable
{
    private readonly string _name;
    private readonly string? _originalValue;

    /// <summary>Sets an environment variable for the current process until this context is disposed.</summary>
    /// <param name="name">The name of the environment variable.</param>
    /// <param name="value">The value to set, or <see langword="null"/> to remove it.</param>
    public EnvironmentVariableContext(string name, string? value)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        _name = name;
        _originalValue = System.Environment.GetEnvironmentVariable(_name, EnvironmentVariableTarget.Process);
        System.Environment.SetEnvironmentVariable(_name, value, EnvironmentVariableTarget.Process);
    }

    /// <summary>Restores the value that was present when this context was created.</summary>
    public void Dispose() => System.Environment.SetEnvironmentVariable(_name, _originalValue, EnvironmentVariableTarget.Process);
}
