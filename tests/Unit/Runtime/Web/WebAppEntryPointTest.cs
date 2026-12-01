using Anarchy.Toolkit.Bootstrap.Extensions.Microsoft.Extensions.Hosting;
using Anarchy.Toolkit.Bootstrap.Infrastructure.Entity.Configuration;
using Anarchy.Toolkit.Runtime.Host;
using Anarchy.Toolkit.Runtime.Web;
using Anarchy.Toolkit.Tests.Unit.Runtime.Host.Fixture;
using Anarchy.Toolkit.Tests.Unit.Runtime.Web.Fixture;
using AwesomeAssertions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using System.Net;

namespace Anarchy.Toolkit.Tests.Unit.Runtime.Web;

public class WebAppEntryPointTest
{
    [Fact]
    public void BuildWebHost_RunsTheHookBeforeTheStartup()
    {
        var calls = new List<string>();

        using var host = WebAppEntryPoint.BuildWebHost<TestWebStartup>([], new WebHostOptions(), builder => {
            calls.Add("hook");
            builder.UseEnvironment(HostProbe.QaEnvironment);
            builder.ConfigureAppConfiguration((context, _) => {
                calls.Add("configuration");
                AppEnvironments.Attach(context.HostingEnvironment, HostProbe.LocalOptions(HostProbe.QaEnvironment));
            });
        });

        calls.Should().Equal("hook", "configuration");
        host.Services.GetRequiredService<IAppHostContext>().Kind.Should().Be(HostKind.Web);
        host.Services.GetRequiredService<HostProbe>().Should().Be(new HostProbe(HostKind.Web, true));
    }

    [Fact]
    public async Task BuildContainerWebHost_RunsTheHookBeforeTheConfigurationCallbackAndTheStartup()
    {
        var calls = new List<string>();
        bool? isLocalInConfiguration = null;

        await using var app = WebAppEntryPoint.BuildContainerWebHost<TestWebStartup>(
            [],
            builder => {
                calls.Add("hook");
                AppEnvironments.Attach(builder.Environment, HostProbe.LocalOptions(builder.Environment.EnvironmentName));
            },
            (_, environment) => {
                calls.Add("configuration");
                isLocalInConfiguration = environment.IsLocal();
            },
            null);

        calls.Should().Equal("hook", "configuration");
        isLocalInConfiguration.Should().BeTrue();
        app.Services.GetRequiredService<IAppHostContext>().Kind.Should().Be(HostKind.Container);
        app.Services.GetRequiredService<HostProbe>().Should().Be(new HostProbe(HostKind.Container, true));
    }

    [Fact]
    public async Task BuildContainerWebHost_TrustsOnlyTheConfiguredProxies()
    {
        var options = new ContainerWebHostOptions { Port = 8080 };
        options.KnownProxies.Add(IPAddress.Parse("10.0.0.1"));

        await using var app = WebAppEntryPoint.BuildContainerWebHost<TestWebStartup>([], null, null, options);

        var forwarded = app.Services.GetRequiredService<IOptions<ForwardedHeadersOptions>>().Value;
        forwarded.KnownProxies.Should().Equal(IPAddress.Parse("10.0.0.1"));
        forwarded.KnownIPNetworks.Should().BeEmpty();
    }

    [Fact]
    public async Task BuildContainerWebHost_TrustsAnyProxyByDefault()
    {
        await using var app = WebAppEntryPoint.BuildContainerWebHost<TestWebStartup>([], null, null, null);

        var forwarded = app.Services.GetRequiredService<IOptions<ForwardedHeadersOptions>>().Value;
        forwarded.KnownProxies.Should().BeEmpty();
        forwarded.KnownIPNetworks.Should().BeEmpty();
    }

    [Fact]
    public void Options_KeepTheExistingDefaults()
    {
        var web = new WebHostOptions();
        var container = new ContainerWebHostOptions();

        web.PortInsecure.Should().Be(5000);
        web.PortSecure.Should().Be(5001);
        container.Port.Should().BeNull();
        container.KnownProxies.Should().BeEmpty();
        container.KnownIPNetworks.Should().BeEmpty();
    }

    [Fact]
    public async Task BuildContainerWebHost_ServesTheHealthEndpointsWhateverTheStartupPipeline()
    {
        await using var app = WebAppEntryPoint.BuildContainerWebHost<TestWebStartup>([], null, null,
            new ContainerWebHostOptions { Port = 0 });
        await app.StartAsync(TestContext.Current.CancellationToken);
        var address = app.Urls.First().Replace("0.0.0.0", "localhost");
        using var client = new HttpClient { BaseAddress = new Uri(address) };

        using var instance = await client.GetAsync("/health/instance", TestContext.Current.CancellationToken);
        using var services = await client.GetAsync("/health/services", TestContext.Current.CancellationToken);
        using var status = await client.GetAsync("/health/status", TestContext.Current.CancellationToken);

        instance.StatusCode.Should().Be(HttpStatusCode.OK);
        (await instance.Content.ReadAsStringAsync(TestContext.Current.CancellationToken))
            .Should().Be("{\"status\":\"healthy\"}");
        services.StatusCode.Should().Be(HttpStatusCode.OK);
        status.StatusCode.Should().Be(HttpStatusCode.OK);

        await app.StopAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task BuildContainerWebHost_AddsTheHealthEndpointsOnceWhenTheStartupAddsThemToo()
    {
        await using var app = WebAppEntryPoint.BuildContainerWebHost<HealthWebStartup>([], null, null,
            new ContainerWebHostOptions { Port = 0 });
        await app.StartAsync(TestContext.Current.CancellationToken);
        var address = app.Urls.First().Replace("0.0.0.0", "localhost");
        using var client = new HttpClient { BaseAddress = new Uri(address) };

        using var services = await client.GetAsync("/health/services", TestContext.Current.CancellationToken);

        services.StatusCode.Should().Be(HttpStatusCode.InternalServerError);
        app.Services.GetRequiredService<ScopedCheckCounter>().Instances.Should().Be(1);

        await app.StopAsync(TestContext.Current.CancellationToken);
    }
}
