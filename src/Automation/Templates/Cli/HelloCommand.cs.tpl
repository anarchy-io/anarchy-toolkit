using Anarchy.Toolkit.Runtime.Cli.Command;
using Anarchy.Toolkit.Runtime.Cli.Wizard;

namespace {{Namespace}}.Presentation.Command;

/// <summary>A sample command: greets the name given as its argument, or asks for one when interactive.</summary>
public sealed class HelloCommand(IWizardPrompter prompter) : ICliCommand
{
    public string Name => "hello";
    public string Usage => "hello [<name>]";
    public string Description => "Say hello.";

    public Task<int> RunAsync(CliCommandContext context, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var name = context.Arguments.FirstOrDefault()
                   ?? (context.Interactive ? prompter.Ask("Name", "world", _ => null) : "world");
        prompter.Info($"Hello, {name}!");
        return Task.FromResult(CliExitCode.Success);
    }
}
