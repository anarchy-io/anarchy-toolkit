using Anarchy.Toolkit.Core.Telemetry;
using Anarchy.Toolkit.Runtime.Workers.DependencyInjection.Module;
using Anarchy.Toolkit.Runtime.Workers.Extensions.Microsoft.Extensions.DependencyInjection;
using Anarchy.Toolkit.Runtime.Workers.Service.Worker;
using AwesomeAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Moq;

namespace Anarchy.Toolkit.Tests.Unit.Runtime.Workers.Extensions.Microsoft.Extensions.DependencyInjection;

public sealed class HeartbeatServiceCollectionExtensionsTest
{
    private static ServiceCollection CreateServices(IConfiguration configuration)
    {
        var services = new ServiceCollection();
        services.AddSingleton(configuration);
        services.AddSingleton(AppTelemetry.Null);
        return services;
    }

    [Fact]
    public void AddHeartbeat_WithoutOptions_RegistersTheDefaults()
    {
        using var provider = CreateServices(new ConfigurationBuilder().Build()).AddHeartbeat().BuildServiceProvider();

        provider.GetRequiredService<HeartbeatOptions>().Should().Be(new HeartbeatOptions());
        provider.GetRequiredKeyedService<string>(HeartbeatServiceCollectionExtensions.HeartbeatMetricSuffixKey)
                .Should().Be("heartbeat");
        provider.GetServices<IHostedService>().Should().ContainSingle().Which.Should().BeOfType<HeartbeatWorker>();
    }

    [Fact]
    public void AddHeartbeat_BuildsTheOptionsFromTheConfiguration()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Beat:Seconds"] = "5" })
            .Build();

        using var provider = CreateServices(configuration)
            .AddHeartbeat(config => new HeartbeatOptions
            {
                Interval = TimeSpan.FromSeconds(config.GetValue<int>("Beat:Seconds")),
                MetricSuffix = "alive",
            })
            .BuildServiceProvider();

        provider.GetRequiredService<HeartbeatOptions>().Interval.Should().Be(TimeSpan.FromSeconds(5));
        provider.GetRequiredKeyedService<string>(HeartbeatServiceCollectionExtensions.HeartbeatMetricSuffixKey)
                .Should().Be("alive");
    }

    [Fact]
    public void AddHeartbeat_CalledTwiceAndThroughTheModule_RegistersOneWorker()
    {
        var configuration = new ConfigurationBuilder().Build();
        var services = CreateServices(configuration);

        services.AddHeartbeat().AddHeartbeat(_ => new HeartbeatOptions { MetricSuffix = "ignored" });
        new ModuleHeartbeat().RegisterServices(services, configuration, Mock.Of<IHostEnvironment>());
        using var provider = services.BuildServiceProvider();

        services.Count(d => d.ServiceType == typeof(IHostedService)).Should().Be(1);
        provider.GetServices<IHostedService>().Should().ContainSingle();
        provider.GetRequiredService<HeartbeatOptions>().MetricSuffix.Should().Be("heartbeat", "the first registration wins");
    }

    [Fact]
    public void ModuleHeartbeat_UsesTheCallerSuppliedOptions()
    {
        var configuration = new ConfigurationBuilder().Build();
        var services = CreateServices(configuration);

        new ModuleHeartbeat(_ => new HeartbeatOptions { Interval = TimeSpan.FromSeconds(7) })
            .RegisterServices(services, configuration, Mock.Of<IHostEnvironment>());
        using var provider = services.BuildServiceProvider();

        provider.GetRequiredService<HeartbeatOptions>().Interval.Should().Be(TimeSpan.FromSeconds(7));
        provider.GetServices<IHostedService>().Should().ContainSingle().Which.Should().BeOfType<HeartbeatWorker>();
    }
}
