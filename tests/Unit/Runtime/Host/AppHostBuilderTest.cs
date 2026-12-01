using Anarchy.Toolkit.Bootstrap.Extensions.Microsoft.Extensions.Hosting;
using Anarchy.Toolkit.Bootstrap.Infrastructure.Entity.Configuration;
using Anarchy.Toolkit.Runtime.Host;
using Anarchy.Toolkit.Tests.Unit.Runtime.Host.Fixture;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Anarchy.Toolkit.Tests.Unit.Runtime.Host;

public class AppHostBuilderTest
{
    [Fact]
    public void ForJob_RunsTheHookBeforeTheConfigurationCallbackAndTheStartup()
    {
        var calls = new List<string>();
        bool? isLocalInConfiguration = null;

        using var host = AppHostBuilder.ForJob<TestJobStartup>(
            builder => {
                calls.Add("hook");
                ClassifyQaAsLocal(builder);
            },
            (context, _) => {
                calls.Add("configuration");
                isLocalInConfiguration = context.HostingEnvironment.IsLocal();
            });

        calls.Should().Equal("hook", "configuration");
        isLocalInConfiguration.Should().BeTrue();
        host.Services.GetRequiredService<HostProbe>().Should().Be(new HostProbe(HostKind.Job, true));
    }

    [Fact]
    public void ForWorker_RunsTheHookBeforeTheConfigurationCallbackAndTheStartup()
    {
        var calls = new List<string>();
        bool? isLocalInConfiguration = null;

        using var host = AppHostBuilder.ForWorker<TestJobStartup>(
            builder => {
                calls.Add("hook");
                ClassifyQaAsLocal(builder);
            },
            (context, _) => {
                calls.Add("configuration");
                isLocalInConfiguration = context.HostingEnvironment.IsLocal();
            },
            new AppHostOptions { UseSystemd = false });

        calls.Should().Equal("hook", "configuration");
        isLocalInConfiguration.Should().BeTrue();
        host.Services.GetRequiredService<HostProbe>().Should().Be(new HostProbe(HostKind.Worker, true));
    }

    [Fact]
    public void ForJob_WithoutHook_RegistersTheJobHostKind()
    {
        using var host = AppHostBuilder.ForJob<TestJobStartup>();

        host.Services.GetRequiredService<IAppHostContext>().Kind.Should().Be(HostKind.Job);
    }

    [Fact]
    public void ForJob_KeepsAHostContextRegisteredByTheHook()
    {
        using var host = AppHostBuilder.ForJob<TestJobStartup>(
            builder => builder.ConfigureServices(services =>
                services.AddSingleton<IAppHostContext>(new AppHostContext(HostKind.LambdaJob))),
            null);

        host.Services.GetRequiredService<IAppHostContext>().Kind.Should().Be(HostKind.LambdaJob);
        host.Services.GetRequiredService<HostProbe>().Kind.Should().Be(HostKind.LambdaJob);
    }

    [Fact]
    public void AppHostOptions_KeepsSystemdOnByDefault()
    {
        new AppHostOptions().UseSystemd.Should().BeTrue();
    }

    [Fact]
    public void JobEntryPoint_CallsTheHookAndRegistersTheJobHostKind()
    {
        using var entryPoint = new TestJobEntryPoint();

        entryPoint.Services.GetRequiredService<HostProbe>().Should().Be(new HostProbe(HostKind.Job, true));
    }

    [Fact]
    public void WorkerEntryPoint_CallsTheHookAndRegistersTheWorkerHostKind()
    {
        using var entryPoint = new TestWorkerEntryPoint();

        entryPoint.App.Services.GetRequiredService<HostProbe>().Should().Be(new HostProbe(HostKind.Worker, true));
    }

    internal static void ClassifyQaAsLocal(IHostBuilder builder)
    {
        builder.UseEnvironment(HostProbe.QaEnvironment);
        builder.ConfigureAppConfiguration((context, _) =>
            AppEnvironments.Attach(context.HostingEnvironment, HostProbe.LocalOptions(HostProbe.QaEnvironment)));
    }

    private sealed class TestJobEntryPoint : JobEntryPointBase<TestJobStartup>
    {
        public IServiceProvider Services => App.Services;

        protected override void ConfigureHostBuilder(IHostBuilder builder)
        {
            ClassifyQaAsLocal(builder);
        }
    }

    private sealed class TestWorkerEntryPoint() : WorkerEntryPointBase<TestJobStartup>(new AppHostOptions { UseSystemd = false })
    {
        protected override void ConfigureHostBuilder(IHostBuilder builder)
        {
            ClassifyQaAsLocal(builder);
        }
    }
}
