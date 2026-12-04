namespace Anarchy.Toolkit.Runtime.Cli.Command;

/// <summary>
/// A command of a command-line application, selected by its <see cref="Name"/> (the first argument) and registered
/// with <c>AddCliCommand&lt;TCommand&gt;()</c>.
/// </summary>
/// <example>
/// <code language="csharp">
/// public sealed class GreetCommand(IWizardPrompter prompter) : ICliCommand
/// {
///     public string Name => "greet";
///     public string Usage => "greet [&lt;name&gt;]";
///     public string Description => "Say hello.";
///
///     public Task&lt;int&gt; RunAsync(CliCommandContext context, CancellationToken cancellationToken)
///     {
///         var name = context.Arguments.FirstOrDefault()
///                    ?? (context.Interactive ? prompter.Ask("Name", "world", _ =&gt; null) : "world");
///         prompter.Info($"Hello, {name}!");
///         return Task.FromResult(CliExitCode.Success);
///     }
/// }
/// </code>
/// </example>
public interface ICliCommand
{
    /// <summary>The name that selects the command, matched case-insensitively (e.g. <c>greet</c>).</summary>
    string Name { get; }

    /// <summary>The invocation shown in the usage, without the executable name (e.g. <c>greet [&lt;name&gt;]</c>).</summary>
    string Usage { get; }

    /// <summary>A one-line description shown in the usage.</summary>
    string Description { get; }

    /// <summary>Runs the command.</summary>
    /// <param name="context">The arguments after the command name and whether input can be prompted for.</param>
    /// <param name="cancellationToken">Cancelled when the process is interrupted.</param>
    /// <returns>The process exit code; see <see cref="CliExitCode"/>.</returns>
    Task<int> RunAsync(CliCommandContext context, CancellationToken cancellationToken);
}
