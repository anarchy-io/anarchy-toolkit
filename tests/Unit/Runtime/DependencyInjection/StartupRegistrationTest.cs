using Anarchy.Toolkit.Bootstrap.DependencyInjection.Module.Configuration;
using Anarchy.Toolkit.Bootstrap.DependencyInjection.Module.Configuration.Entity;
using Anarchy.Toolkit.Bootstrap.DependencyInjection.Module.Configuration.Service;
using Anarchy.Toolkit.Bootstrap.Infrastructure.Entity.Configuration;
using Anarchy.Toolkit.Core.Extensions.Microsoft.Extensions.DependencyInjection;
using Anarchy.Toolkit.Infrastructure.CorrelationId.Core.Entity;
using Anarchy.Toolkit.Runtime.Host;
using Anarchy.Toolkit.Runtime.Web.Composition;
using AwesomeAssertions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Moq;

namespace Anarchy.Toolkit.Tests.Unit.Runtime.DependencyInjection;

public class StartupRegistrationTest
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ConfigureServices_PreservesCorrelationOptionsAndBindsListsOnce(bool web)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Values:0"] = "first",
            ["Values:1"] = "second",
        }).Build();
        var services = new ServiceCollection();
        var options = new CorrelationIdOptions { CorrelationIdHeaderName = "X-Custom-Correlation" };

        if (web)
        {
            var environment = Mock.Of<IWebHostEnvironment>(e => e.EnvironmentName == "Development");
            new TestWebStartup(environment, configuration, options).ConfigureServices(services);
        }
        else
        {
            var environment = Mock.Of<IHostEnvironment>(e => e.EnvironmentName == "Development");
            new TestJobStartup(environment, configuration, options).ConfigureServices(services);
        }

        using var provider = services.BuildServiceProvider();
        provider.GetRequiredService<CorrelationIdOptions>().Should().BeSameAs(options);
        provider.GetRequiredService<TestSettings>().Values.Should().Equal("first", "second");
    }

    public sealed class TestSettings : IAppSettings
    {
        public List<string> Values { get; set; } = [];
    }

    public sealed class TestSettingsModule : ModuleAppSettingsBase<TestSettings> { }

    private sealed class TestJobStartup(IHostEnvironment environment, IConfiguration configuration, CorrelationIdOptions options)
        : JobStartupBase<TestSettingsModule, TestSettings>(environment, configuration)
    {
        protected override IServiceCollection ConfigureJobCustomServices(IServiceCollection services) => services.UseModule(
            new ModuleLibBootstrap<TestSettingsModule, TestSettings>(new ModuleTelemetry(correlationIdOptions: _ => options)),
            Configuration, Environment);
    }

    private sealed class TestWebStartup(IWebHostEnvironment environment, IConfiguration configuration, CorrelationIdOptions options)
        : WebAppStartupBase<TestSettingsModule, TestSettings>(environment, configuration)
    {
        protected override string ApiName => "Test";

        protected override IServiceCollection ConfigureWebCustomServices(IServiceCollection services) => services.UseModule(
            new ModuleLibBootstrap<TestSettingsModule, TestSettings>(new ModuleTelemetry(correlationIdOptions: _ => options)),
            Configuration, Environment);

        public override void Configure(IApplicationBuilder app) { }
    }
}
