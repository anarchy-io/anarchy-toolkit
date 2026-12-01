using Anarchy.Toolkit.Core.Exceptions;

namespace Anarchy.Toolkit.Automation.Core.Service.Preset.Exceptions;

/// <summary>A preset manifest cannot be read or is incomplete.</summary>
/// <param name="path">The manifest's path.</param>
/// <param name="problem">What is wrong.</param>
/// <param name="innerException">The cause, if any.</param>
public sealed class InvalidPresetException(string path, string problem, Exception? innerException = null)
    : InvalidStateException($"The preset manifest {path} is invalid: {problem}", innerException);
