using Anarchy.Toolkit.Core.Health.Checks;
using Anarchy.Toolkit.Core.Health.Endpoints;
using Anarchy.Toolkit.Core.Health.Extensions.Microsoft.Extensions.DependencyInjection;
using Anarchy.Toolkit.Runtime.Workers.Extensions.Microsoft.Extensions.Hosting;
using Anarchy.Toolkit.Runtime.Workers.Service.Worker;
using Anarchy.Toolkit.Tests.Unit.Runtime.Workers.TestAssemblies;
using AwesomeAssertions;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System.Net;

namespace Anarchy.Toolkit.Tests.Unit.Runtime.Workers.Extensions.Microsoft.Extensions.Hosting;

public class ApplicationHealthHostBuilderExtensionsTest
{
    private static async Task<IHost> StartAsync(Action<IServiceCollection> configureServices)
    {
        return await new HostBuilder()
            .UseEnvironment(Environments.Development)
            .ConfigureLogging(logging => logging.ClearProviders())
            .ConfigureServices(configureServices)
            .UseInProcessApplicationHealth(WithMetadataHelper.Assembly, port: 0)
            .StartAsync(TestContext.Current.CancellationToken);
    }

    private static HttpClient Client(IHost host)
    {
        var address = host.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!
            .Addresses.First().Replace("[::]", "localhost").Replace("0.0.0.0", "localhost");

        return new HttpClient { BaseAddress = new Uri(address) };
    }

    [Fact]
    public async Task ServesTheHealthEndpointsFromTheApplicationsOwnContainer()
    {
        var marker = new Marker();
        using var host = await StartAsync(services => services
            .AddSingleton(marker)
            .AddHealthCheck<MarkerCheck>());
        using var client = Client(host);

        using var instance = await client.GetAsync("/health/instance", TestContext.Current.CancellationToken);
        using var services = await client.GetAsync("/health/services", TestContext.Current.CancellationToken);
        using var status = await client.GetAsync("/health/status", TestContext.Current.CancellationToken);
        using var other = await client.GetAsync("/other", TestContext.Current.CancellationToken);
        await host.StopAsync(TestContext.Current.CancellationToken);

        instance.StatusCode.Should().Be(HttpStatusCode.OK);
        services.StatusCode.Should().Be(HttpStatusCode.OK);
        (await services.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).Should().Contain("marker");
        status.StatusCode.Should().Be(HttpStatusCode.OK);
        other.StatusCode.Should().Be(HttpStatusCode.NotFound);
        marker.Runs.Should().Be(1);
        host.Services.GetServices<IHostedService>().OfType<ServiceHealthCheckWorker>().Should().BeEmpty();
    }

    [Fact]
    public async Task UsesTheConfiguredPaths()
    {
        using var host = await StartAsync(services => services
            .Configure<HealthEndpointOptions>(options => options.InstancePath = "/ping"));
        using var client = Client(host);

        using var ping = await client.GetAsync("/ping", TestContext.Current.CancellationToken);
        using var instance = await client.GetAsync("/health/instance", TestContext.Current.CancellationToken);
        await host.StopAsync(TestContext.Current.CancellationToken);

        ping.StatusCode.Should().Be(HttpStatusCode.OK);
        instance.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    private sealed class Marker
    {
        public int Runs;
    }

    private sealed class MarkerCheck(Marker marker) : HealthCheckBase
    {
        protected override string Name => "marker";

        protected override Task CheckAsync(CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref marker.Runs);
            return Task.CompletedTask;
        }
    }
}
