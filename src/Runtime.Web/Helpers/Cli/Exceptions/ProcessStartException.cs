using Anarchy.Toolkit.Core.Exceptions;

namespace Anarchy.Toolkit.Runtime.Web.Helpers.Cli.Exceptions;

/// <summary>
/// Thrown when starting an external process returns no process. An executable the operating system cannot start (e.g.
/// not found) raises <see cref="System.ComponentModel.Win32Exception"/> instead.
/// </summary>
/// <param name="fileName">The executable that could not be started.</param>
public class ProcessStartException(string fileName)
    : ExternalDependencyException($"Could not start process '{fileName}'.")
{
    /// <summary>The executable that could not be started.</summary>
    public string FileName { get; } = fileName;
}
