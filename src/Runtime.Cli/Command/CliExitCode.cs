namespace Anarchy.Toolkit.Runtime.Cli.Command;

/// <summary>
/// The process exit codes used by <see cref="Service.CliApplication"/>; commands may return any other code.
/// </summary>
public static class CliExitCode
{
    /// <summary>The command succeeded, or the usage was shown on request.</summary>
    public const int Success = 0;

    /// <summary>The command failed, was cancelled by the user or threw an unexpected exception.</summary>
    public const int Failure = 1;

    /// <summary>The command line is invalid: an unknown command, or a command that needs input it cannot prompt for.</summary>
    public const int Usage = 2;

    /// <summary>The process was interrupted (Ctrl+C), following the shell convention of 128 + SIGINT.</summary>
    public const int Interrupted = 130;
}
