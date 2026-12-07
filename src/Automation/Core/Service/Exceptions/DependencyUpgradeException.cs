using Anarchy.Toolkit.Core.Exceptions;

namespace Anarchy.Toolkit.Automation.Core.Service.Exceptions;

/// <summary>
/// Thrown when <see cref="DependencyUpgrader"/> cannot restore, analyse or upgrade a solution's packages.
/// </summary>
/// <param name="message">What failed, including the command output when there is one.</param>
/// <param name="innerException">The exception that caused this one, if any.</param>
public sealed class DependencyUpgradeException(string message, Exception? innerException = null)
    : InvalidStateException(message, innerException);
