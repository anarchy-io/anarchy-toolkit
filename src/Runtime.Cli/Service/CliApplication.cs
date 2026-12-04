using Anarchy.Toolkit.Runtime.Cli.Command;
using Anarchy.Toolkit.Runtime.Cli.Wizard;

namespace Anarchy.Toolkit.Runtime.Cli.Service;

/// <summary>
/// Dispatches the command line to the registered <see cref="ICliCommand"/> named by its first argument, and turns the
/// outcome into an exit code.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item>No arguments, <c>--help</c>, <c>-h</c> or <c>help</c> show the usage of every command and return
/// <see cref="CliExitCode.Success"/>; <c>&lt;command&gt; --help</c> shows that command's usage.</item>
/// <item>An unknown command is reported with the usage and returns <see cref="CliExitCode.Usage"/>.</item>
/// <item>Cancellation returns <see cref="CliExitCode.Interrupted"/>; any other exception a command throws is reported
/// through the <see cref="IWizardPrompter"/> and returns <see cref="CliExitCode.Failure"/>.</item>
/// </list>
/// </remarks>
/// <param name="commands">The registered commands; names must be unique, ignoring case.</param>
/// <param name="prompter">The console interactions used for the usage and errors.</param>
/// <param name="options">How the application presents itself.</param>
public sealed class CliApplication(IEnumerable<ICliCommand> commands, IWizardPrompter prompter, CliApplicationOptions options)
{
    private static readonly string[] HelpFlags = ["--help", "-h", "help"];

    private readonly IReadOnlyList<ICliCommand> _commands = commands.ToArray();

    /// <summary>
    /// Runs the command given by <paramref name="args"/>.
    /// </summary>
    /// <param name="args">The command-line arguments, without the executable name.</param>
    /// <param name="interactive">Whether input can be prompted for.</param>
    /// <param name="cancellationToken">Cancelled when the process is interrupted.</param>
    /// <returns>The process exit code.</returns>
    public async Task<int> RunAsync(IReadOnlyList<string> args, bool interactive, CancellationToken cancellationToken)
    {
        if (args.Count == 0 || HelpFlags.Contains(args[0], StringComparer.Ordinal))
        {
            prompter.ShowUsage(Usage(_commands));
            return CliExitCode.Success;
        }

        var command = _commands.FirstOrDefault(candidate => string.Equals(candidate.Name, args[0], StringComparison.OrdinalIgnoreCase));
        if (command is null)
        {
            prompter.Error($"Unknown command '{args[0]}'.");
            prompter.ShowUsage(Usage(_commands));
            return CliExitCode.Usage;
        }
        if (args is [_, "--help" or "-h"])
        {
            prompter.ShowUsage(Usage([command]));
            return CliExitCode.Success;
        }

        try
        {
            return await command.RunAsync(new CliCommandContext(args.Skip(1).ToArray(), interactive), cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            prompter.Error("Interrupted.");
            return CliExitCode.Interrupted;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            prompter.Error($"Failed: {exception.Message}");
            return CliExitCode.Failure;
        }
    }

    /// <summary>The usage of <paramref name="shown"/>, each prefixed with the executable name.</summary>
    internal CliUsage Usage(IEnumerable<ICliCommand> shown) => new(
        options.Title ?? $"{options.Name} commands",
        [
            .. shown.Select(command => new CliCommandUsage($"{options.Name} {command.Usage}", command.Description)),
            new CliCommandUsage($"{options.Name} [<command>] --help", "Show this help.")
        ],
        options.Note);
}
