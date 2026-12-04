using Anarchy.Toolkit.Core.Composition.Module;
using Anarchy.Toolkit.Runtime.Cli;
using Anarchy.Toolkit.Runtime.Cli.Command;
using Anarchy.Toolkit.Runtime.Cli.Extensions.Microsoft.Extensions.DependencyInjection;
using Anarchy.Toolkit.Runtime.Cli.Service;
using Anarchy.Toolkit.Runtime.Cli.Wizard;
using AwesomeAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Moq;

namespace Anarchy.Toolkit.Tests.Unit.Runtime.Cli.Service;

public class CliApplicationTest
{
    private readonly Mock<IWizardPrompter> _prompter = new();

    [Theory]
    [InlineData]
    [InlineData("--help")]
    [InlineData("-h")]
    [InlineData("help")]
    public async Task RunAsync_GivenNoCommandOrHelp_ShowsEveryCommandAndSucceeds(params string[] args)
    {
        CliUsage? shown = null;
        _prompter.Setup(prompter => prompter.ShowUsage(It.IsAny<CliUsage>())).Callback<CliUsage>(usage => shown = usage);

        var exitCode = await Application(new GreetCommand()).RunAsync(args, interactive: false, TestContext.Current.CancellationToken);

        exitCode.Should().Be(CliExitCode.Success);
        shown!.Title.Should().Be("my-tool commands");
        shown.Commands.Select(command => command.Usage).Should().Equal("my-tool greet [<name>]", "my-tool [<command>] --help");
    }

    [Fact]
    public async Task RunAsync_GivenCommandHelp_ShowsOnlyThatCommand()
    {
        CliUsage? shown = null;
        _prompter.Setup(prompter => prompter.ShowUsage(It.IsAny<CliUsage>())).Callback<CliUsage>(usage => shown = usage);

        var exitCode = await Application(new GreetCommand(), new FailingCommand())
            .RunAsync(["greet", "--help"], interactive: false, TestContext.Current.CancellationToken);

        exitCode.Should().Be(CliExitCode.Success);
        shown!.Commands.Select(command => command.Usage).Should().Equal("my-tool greet [<name>]", "my-tool [<command>] --help");
    }

    [Fact]
    public async Task RunAsync_GivenUnknownCommand_ReportsItAndReturnsUsage()
    {
        var exitCode = await Application(new GreetCommand()).RunAsync(["nope"], interactive: false, TestContext.Current.CancellationToken);

        exitCode.Should().Be(CliExitCode.Usage);
        _prompter.Verify(prompter => prompter.Error("Unknown command 'nope'."));
        _prompter.Verify(prompter => prompter.ShowUsage(It.IsAny<CliUsage>()));
    }

    [Fact]
    public async Task RunAsync_GivenCommand_PassesTheRemainingArgumentsAndReturnsItsExitCode()
    {
        var greet = new GreetCommand();

        var exitCode = await Application(greet).RunAsync(["GREET", "Ada"], interactive: true, TestContext.Current.CancellationToken);

        exitCode.Should().Be(7);
        greet.Context.Should().BeEquivalentTo(new CliCommandContext(["Ada"], true));
    }

    [Fact]
    public async Task RunAsync_GivenThrowingCommand_ReportsTheFailure()
    {
        var exitCode = await Application(new FailingCommand()).RunAsync(["fail"], interactive: false, TestContext.Current.CancellationToken);

        exitCode.Should().Be(CliExitCode.Failure);
        _prompter.Verify(prompter => prompter.Error("Failed: Boom"));
    }

    [Fact]
    public async Task RunAsync_GivenCancellation_ReturnsInterrupted()
    {
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        var exitCode = await Application(new CancellingCommand()).RunAsync(["wait"], interactive: false, cancellation.Token);

        exitCode.Should().Be(CliExitCode.Interrupted);
    }

    [Fact]
    public async Task CliEntryPoint_GivenStartup_RunsTheRegisteredCommandWithDefaultServices()
    {
        var configuration = new ConfigurationBuilder().Build();
        var environment = new Mock<IHostEnvironment>();
        environment.SetupGet(value => value.ApplicationName).Returns("app");

        var exitCode = await CliEntryPoint.RunAsync(["greet"], new Startup(), configuration, environment.Object,
                                                    interactive: false, TestContext.Current.CancellationToken);

        exitCode.Should().Be(7);
    }

    [Fact]
    public void AddCli_RegistersTheApplicationAndSpectrePrompter()
    {
        using var provider = new ServiceCollection()
            .AddCli(new CliApplicationOptions("my-tool"))
            .AddCliCommand<GreetCommand>()
            .AddCliCommand<GreetCommand>()
            .BuildServiceProvider();

        provider.GetRequiredService<IWizardPrompter>().Should().BeOfType<SpectreWizardPrompter>();
        provider.GetRequiredService<CliApplication>().Should().NotBeNull();
        provider.GetServices<ICliCommand>().Should().ContainSingle();
    }

    private CliApplication Application(params ICliCommand[] commands) =>
        new(commands, _prompter.Object, new CliApplicationOptions("my-tool"));

    private sealed class Startup : IDependencyInjectionModule
    {
        public IServiceCollection RegisterServices(IServiceCollection services, IConfiguration configuration, IHostEnvironment environment) =>
            services.AddSingleton(new Mock<IWizardPrompter>().Object).AddCliCommand<GreetCommand>();
    }

    private sealed class GreetCommand : ICliCommand
    {
        public CliCommandContext? Context { get; private set; }
        public string Name => "greet";
        public string Usage => "greet [<name>]";
        public string Description => "Say hello.";

        public Task<int> RunAsync(CliCommandContext context, CancellationToken cancellationToken)
        {
            Context = context;
            return Task.FromResult(7);
        }
    }

    private sealed class FailingCommand : ICliCommand
    {
        public string Name => "fail";
        public string Usage => "fail";
        public string Description => "Fail.";

        public Task<int> RunAsync(CliCommandContext context, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("Boom");
    }

    private sealed class CancellingCommand : ICliCommand
    {
        public string Name => "wait";
        public string Usage => "wait";
        public string Description => "Wait.";

        public async Task<int> RunAsync(CliCommandContext context, CancellationToken cancellationToken)
        {
            await Task.Delay(Timeout.Infinite, cancellationToken);
            return CliExitCode.Success;
        }
    }
}
