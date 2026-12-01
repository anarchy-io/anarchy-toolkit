using Amazon.Lambda.APIGatewayEvents;
using Amazon.Lambda.TestUtilities;
using Anarchy.Toolkit.Bootstrap.Extensions.Microsoft.Extensions.Hosting;
using Anarchy.Toolkit.Bootstrap.Infrastructure.Entity.Configuration;
using Anarchy.Toolkit.Runtime.Host;
using Anarchy.Toolkit.Runtime.Web.Aws;
using Anarchy.Toolkit.Tests.Unit.Runtime.Host.Fixture;
using Anarchy.Toolkit.Tests.Unit.Runtime.Web.Fixture;
using AwesomeAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Anarchy.Toolkit.Tests.Unit.Runtime.Web.Aws;

public class AwsWebAppEntryPointBaseTest
{
    [Fact]
    public void Init_CallsTheHookBeforeTheConfigurationCallbackAndTheStartup()
    {
        var entryPoint = new TestLambdaEntryPoint();

        entryPoint.Calls.Should().Equal("hook", "configuration");
        entryPoint.IsLocalInConfiguration.Should().BeTrue();
        entryPoint.Services!.GetRequiredService<IAppHostContext>().Kind.Should().Be(HostKind.Lambda);
        entryPoint.Services!.GetRequiredService<HostProbe>().Should().Be(new HostProbe(HostKind.Lambda, true));
    }

    [Fact]
    public async Task FunctionHandler_ServesTheHealthEndpointsThroughTheStartupPipeline()
    {
        var entryPoint = new HealthLambdaEntryPoint();

        var instance = await entryPoint.FunctionHandlerAsync(
            new APIGatewayProxyRequest { HttpMethod = "GET", Path = "/health/instance" }, new TestLambdaContext());
        var services = await entryPoint.FunctionHandlerAsync(
            new APIGatewayProxyRequest { HttpMethod = "GET", Path = "/health/services" }, new TestLambdaContext());
        var status = await entryPoint.FunctionHandlerAsync(
            new APIGatewayProxyRequest { HttpMethod = "GET", Path = "/health/status" }, new TestLambdaContext());

        instance.StatusCode.Should().Be(200);
        instance.Body.Should().Be("{\"status\":\"healthy\"}");
        services.StatusCode.Should().Be(500);
        services.Body.Should().NotContain("secret connection string");
        status.StatusCode.Should().Be(200);
    }

    private sealed class HealthLambdaEntryPoint : AwsWebAppEntryPointBase<HealthWebStartup>
    {
        protected override void ConfigureWebHostBuilder(IWebHostBuilder builder)
        {
            builder.UseEnvironment(HostProbe.QaEnvironment);
            builder.ConfigureAppConfiguration((context, _) =>
                AppEnvironments.Attach(context.HostingEnvironment, new AppEnvironmentOptions()));
        }
    }

    private sealed class TestLambdaEntryPoint : AwsWebAppEntryPointBase<TestWebStartup>
    {
        public List<string> Calls { get; } = [];

        public bool? IsLocalInConfiguration { get; private set; }

        public IServiceProvider? Services { get; private set; }

        protected override void ConfigureWebHostBuilder(IWebHostBuilder builder)
        {
            Calls.Add("hook");
            builder.UseEnvironment(HostProbe.QaEnvironment);
            builder.ConfigureAppConfiguration((context, _) =>
                AppEnvironments.Attach(context.HostingEnvironment, HostProbe.LocalOptions(HostProbe.QaEnvironment)));
        }

        protected override void ConfigureAppConfiguration(WebHostBuilderContext context, IConfigurationBuilder builder)
        {
            Calls.Add("configuration");
            IsLocalInConfiguration = context.HostingEnvironment.IsLocal();
        }

        protected override void PostCreateHost(IHost webHost)
        {
            base.PostCreateHost(webHost);
            Services = webHost.Services;
        }
    }
}
