using Anarchy.Toolkit.Bootstrap.DependencyInjection.Module.Configuration.Entity;
using Anarchy.Toolkit.Bootstrap.Infrastructure.Entity.Configuration;
using Anarchy.Toolkit.Runtime.DependencyInjection;
using Anarchy.Toolkit.Runtime.Host;
using Anarchy.Toolkit.Tests.Unit.Runtime.Host.Fixture;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Anarchy.Toolkit.Tests.Unit.Runtime.Host;

public class MetricsFlushOnShutdownServiceTest
{
    [Fact]
    public async Task AddDefaults_RegistersTheServiceOnce_AndItFlushesWhenTheHostStops()
    {
        var recorder = new FlushCountingRecorder();
        var services = new ServiceCollection().AddSingleton(recorder.Telemetry);
        DiFactory<TestSettingsModule, TestSettings>.AddDefaults(services);
        DiFactory<TestSettingsModule, TestSettings>.AddDefaults(services);
        await using var provider = services.BuildServiceProvider();

        var flushers = provider.GetServices<IHostedService>().OfType<MetricsFlushOnShutdownService>().ToArray();
        flushers.Should().ContainSingle();

        await flushers[0].StartAsync(TestContext.Current.CancellationToken);
        recorder.Flushes.Should().Be(0);
        await flushers[0].StopAsync(TestContext.Current.CancellationToken);
        recorder.Flushes.Should().Be(1);
    }

    [Fact]
    public async Task StopAsync_DoesNotThrowWhenTheFlushFails_OrWithoutAFlushableRecorder()
    {
        var recorder = new FlushCountingRecorder { FailFlush = true };
        await using var withFailingRecorder = new ServiceCollection().AddSingleton(recorder.Telemetry).BuildServiceProvider();
        await using var withoutRecorder = new ServiceCollection().BuildServiceProvider();

        await new MetricsFlushOnShutdownService(withFailingRecorder).StopAsync(TestContext.Current.CancellationToken);
        await new MetricsFlushOnShutdownService(withoutRecorder).StopAsync(TestContext.Current.CancellationToken);

        recorder.Flushes.Should().Be(1);
    }

    public sealed class TestSettings : IAppSettings;

    public sealed class TestSettingsModule : ModuleAppSettingsBase<TestSettings>;
}
