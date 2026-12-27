using Anarchy.Toolkit.Bootstrap.Extensions.Microsoft.Extensions.Hosting;
using Anarchy.Toolkit.Core.Service.Host;
using Anarchy.Toolkit.Runtime;
using Anarchy.Toolkit.Runtime.Aws.Host;
using Anarchy.Toolkit.Runtime.Host;
using Anarchy.Toolkit.Runtime.Workers.Extensions.Microsoft.Extensions.DependencyInjection;
using Anarchy.Toolkit.Testing.Telemetry;
using Anarchy.Toolkit.Tests.Unit.Runtime.Host;
using Anarchy.Toolkit.Tests.Unit.Runtime.Host.Fixture;
using AwesomeAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Anarchy.Toolkit.Tests.Unit.Runtime.Aws.Host;

public class LambdaJobEntryPointBaseTest
{
    private const string HeartbeatMetric = "lambda_job_entry_point.invoke_async.heartbeat";

    [Fact]
    public void Constructor_CallsTheHookBeforeTheStartupAndRegistersTheLambdaJobHostKind()
    {
        using var entryPoint = new TestLambdaJobEntryPoint();

        entryPoint.Calls.Should().Equal("hook", "configuration");
        entryPoint.IsLocalInConfiguration.Should().BeTrue();
        entryPoint.Services.GetRequiredService<IAppHostContext>().Kind.Should().Be(HostKind.LambdaJob);
        entryPoint.Services.GetRequiredService<HostProbe>().Should().Be(new HostProbe(HostKind.LambdaJob, true));
    }

    [Fact]
    public async Task InvokeAsync_WithTheHeartbeat_RecordsAStartAndAnEndBeat()
    {
        using var telemetry = HeartbeatJobStartup.Reset();
        await using var entryPoint = new HeartbeatLambdaJobEntryPoint();
        var ran = false;

        await entryPoint.RunAsync(_ => { ran = true; return Task.CompletedTask; });

        ran.Should().BeTrue();
        var beats = telemetry.Metrics.Named(HeartbeatMetric);
        beats.Select(b => b.Tags["phase"]).Should().Equal("start", "end");
        beats[1].Tags["success"].Should().Be(true);
    }

    [Fact]
    public async Task InvokeAsync_WhenTheHandlerThrows_RecordsTheEndBeatAndRethrowsTheSameException()
    {
        using var telemetry = HeartbeatJobStartup.Reset();
        await using var entryPoint = new HeartbeatLambdaJobEntryPoint();
        var failure = new InvalidOperationException("boom");

        var act = () => entryPoint.RunAsync(_ => throw failure);

        (await act.Should().ThrowAsync<InvalidOperationException>()).Which.Should().BeSameAs(failure);
        var beats = telemetry.Metrics.Named(HeartbeatMetric);
        beats.Select(b => b.Tags["phase"]).Should().Equal("start", "end");
        beats[1].Tags["success"].Should().Be(false);
    }

    [Fact]
    public async Task InvokeAsync_WithoutTheHeartbeat_RecordsNoBeat()
    {
        await using var entryPoint = new PlainLambdaJobEntryPoint();
        var ran = false;

        await entryPoint.RunAsync(_ => { ran = true; return Task.CompletedTask; });

        ran.Should().BeTrue();
    }

    [Fact]
    public async Task InvokeAsync_FlushesTheRecorderOncePerInvocation_AlsoWhenTheHandlerThrows()
    {
        var recorder = FlushingJobStartup.Reset();
        await using var entryPoint = new FlushingLambdaJobEntryPoint();

        await entryPoint.RunAsync(_ => Task.CompletedTask);
        var act = () => entryPoint.RunAsync(_ => throw new InvalidOperationException("boom"));
        await act.Should().ThrowAsync<InvalidOperationException>();
        recorder.FailFlush = true;
        await entryPoint.RunAsync(_ => Task.CompletedTask);

        recorder.Flushes.Should().Be(3);
    }

    [Fact]
    public async Task SnapshotHooks_AreRegisteredOnceAndRunTheParticipants()
    {
        await using var entryPoint = new SnapshotLambdaJobEntryPoint();

        entryPoint.Hooks.Registrations.Should().Be(1);
        await entryPoint.Hooks.SnapshotAsync();
        await entryPoint.Hooks.RestoreAsync();

        entryPoint.Hooks.Calls.Should().Equal("before", "after");
    }

    private sealed class SnapshotLambdaJobEntryPoint : LambdaJobEntryPointBase<FlushingJobStartup>
    {
        public SnapshotHooks Hooks { get; } = new();

        protected override void ConfigureHostBuilder(IHostBuilder builder) =>
            builder.ConfigureServices(services => services.AddSingleton<IProcessSnapshotParticipant>(Hooks));

        protected override void RegisterSnapshotHooks(Func<ValueTask> beforeSnapshot, Func<ValueTask> afterRestore) =>
            Hooks.Register(beforeSnapshot, afterRestore);
    }

    private sealed class FlushingJobStartup(IHostEnvironment environment, IConfiguration configuration) : IStartup
    {
        private static FlushCountingRecorder _recorder = new();

        public static FlushCountingRecorder Reset() => _recorder = new FlushCountingRecorder();

        public void ConfigureServices(IServiceCollection services)
        {
            _ = (environment, configuration);
            services.AddSingleton(_recorder.Telemetry);
        }
    }

    private sealed class FlushingLambdaJobEntryPoint : LambdaJobEntryPointBase<FlushingJobStartup>
    {
        public Task RunAsync(Func<IServiceProvider, Task> handler) => InvokeAsync(handler);
    }

    private sealed class HeartbeatJobStartup(IHostEnvironment environment, IConfiguration configuration) : IStartup
    {
        private static TestTelemetry _telemetry = new();

        public static TestTelemetry Reset() => _telemetry = new TestTelemetry();

        public void ConfigureServices(IServiceCollection services)
        {
            _ = (environment, configuration);
            services.AddSingleton(_telemetry.Telemetry);
            services.AddHeartbeat();
        }
    }

    private sealed class HeartbeatLambdaJobEntryPoint : LambdaJobEntryPointBase<HeartbeatJobStartup>
    {
        public Task RunAsync(Func<IServiceProvider, Task> handler) => InvokeAsync(handler);
    }

    private sealed class PlainLambdaJobEntryPoint : LambdaJobEntryPointBase<TestJobStartup>
    {
        public Task RunAsync(Func<IServiceProvider, Task> handler) => InvokeAsync(handler);

        protected override string? HeartbeatMetricSuffix {
            get {
                base.HeartbeatMetricSuffix.Should().BeNull("the startup does not register the heartbeat");
                return base.HeartbeatMetricSuffix;
            }
        }
    }

    private sealed class TestLambdaJobEntryPoint : LambdaJobEntryPointBase<TestJobStartup>
    {
        public List<string> Calls { get; } = [];

        public bool? IsLocalInConfiguration { get; private set; }

        public IServiceProvider Services => App.Services;

        protected override void ConfigureHostBuilder(IHostBuilder builder)
        {
            Calls.Add("hook");
            AppHostBuilderTest.ClassifyQaAsLocal(builder);
        }

        protected override void ConfigureAppConfiguration(
            HostBuilderContext context, IConfigurationBuilder builder)
        {
            Calls.Add("configuration");
            IsLocalInConfiguration = context.HostingEnvironment.IsLocal();
        }
    }
}
