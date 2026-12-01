using Anarchy.Toolkit.Bootstrap.Infrastructure.Entity.Configuration;
using Anarchy.Toolkit.Core.Health.Endpoints;
using Anarchy.Toolkit.Core.Health.Reports;
using Anarchy.Toolkit.Tests.Unit.Runtime.Web.Fixture;
using AwesomeAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System.Net;
using System.Text;
using System.Text.Json.Nodes;

namespace Anarchy.Toolkit.Tests.Unit.Runtime.Web.Service.Host.Middleware;

public class HealthEndpointsMiddlewareTest
{
    private static async Task<IHost> StartAsync(string environment,
                                                Action<IServiceCollection>? configureServices = null)
    {
        return await new HostBuilder()
            .ConfigureLogging(logging => logging.ClearProviders())
            .ConfigureWebHost(web => web
                .UseTestServer()
                .UseEnvironment(environment)
                .ConfigureAppConfiguration((context, _) =>
                    AppEnvironments.Attach(context.HostingEnvironment, new AppEnvironmentOptions()))
                .ConfigureServices(services => configureServices?.Invoke(services))
                .UseStartup<HealthWebStartup>())
            .StartAsync(TestContext.Current.CancellationToken);
    }

    private static async Task<(HttpStatusCode Status, string? ContentType, string Body)> SendAsync(
        IHost host, string path, HttpMethod? method = null)
    {
        using var request = new HttpRequestMessage(method ?? HttpMethod.Get, path);
        using var response = await host.GetTestClient().SendAsync(request, TestContext.Current.CancellationToken);

        return (response.StatusCode, response.Content.Headers.ContentType?.MediaType,
            await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ServesTheThreeDefaultPaths()
    {
        using var host = await StartAsync(Environments.Development);

        var instance = await SendAsync(host, "/health/instance");
        var services = await SendAsync(host, "/health/services");
        var status = await SendAsync(host, "/health/status");

        instance.Should().Be((HttpStatusCode.OK, "application/json", "{\"status\":\"healthy\"}"));
        services.Status.Should().Be(HttpStatusCode.InternalServerError);
        services.ContentType.Should().Be("application/json");
        JsonNode.Parse(services.Body)!["Tests"]![0]!["Name"]!.GetValue<string>().Should().Be("scoped");
        status.Status.Should().Be(HttpStatusCode.OK);
        JsonNode.Parse(status.Body)!["artifact_id"].Should().NotBeNull();
    }

    [Fact]
    public async Task PassesOtherPathsOnAndRejectsOtherMethods()
    {
        using var host = await StartAsync(Environments.Development);

        (await SendAsync(host, "/orders")).Body.Should().Be("next");
        (await SendAsync(host, "/health/services", HttpMethod.Post)).Status
            .Should().Be(HttpStatusCode.MethodNotAllowed);
    }

    [Fact]
    public async Task ResolvesScopedChecksPerRequest()
    {
        using var host = await StartAsync(Environments.Development);
        var counter = host.Services.GetRequiredService<ScopedCheckCounter>();

        await SendAsync(host, "/health/services");
        await SendAsync(host, "/health/services");

        counter.Instances.Should().Be(2);
    }

    [Fact]
    public async Task ExposesExceptionTextLocallyOnly()
    {
        using var local = await StartAsync(Environments.Development);
        using var remote = await StartAsync(Environments.Production);

        (await SendAsync(local, "/health/services")).Body.Should().Contain("secret connection string");
        var remoteBody = (await SendAsync(remote, "/health/services")).Body;
        remoteBody.Should().NotContain("secret connection string");
        JsonNode.Parse(remoteBody)!["Tests"]![0]!["Result"]!.GetValue<string>().Should().Be("failed");
    }

    [Fact]
    public async Task ExposeDetailsOverridesTheEnvironmentDefault()
    {
        using var remote = await StartAsync(Environments.Production,
            services => services.Configure<HealthEndpointOptions>(options => options.ExposeDetails = true));

        (await SendAsync(remote, "/health/services")).Body.Should().Contain("secret connection string");
    }

    [Fact]
    public async Task UsesTheConfiguredPathsAndWriter()
    {
        using var host = await StartAsync(Environments.Production, services => services
            .Configure<HealthEndpointOptions>(options => options.ServicesPath = "/health/service")
            .AddSingleton<IHealthResponseWriter, OkWriter>());

        var custom = await SendAsync(host, "/health/service");
        var old = await SendAsync(host, "/health/services");

        custom.Should().Be((HttpStatusCode.OK, "text/plain", "is_healthy=False;exposed=False"));
        old.Body.Should().Be("next");
    }

    private sealed class OkWriter : DefaultHealthResponseWriter
    {
        public override string ContentType => "text/plain";

        public override async Task<int> WriteReportAsync(Stream body,
                                                         HealthCheckReport report,
                                                         HealthResponseContext context,
                                                         CancellationToken cancellationToken)
        {
            await body.WriteAsync(Encoding.UTF8.GetBytes($"is_healthy={report.Passed};exposed={context.ExposeDetails}"),
                cancellationToken);

            return 200;
        }
    }
}
