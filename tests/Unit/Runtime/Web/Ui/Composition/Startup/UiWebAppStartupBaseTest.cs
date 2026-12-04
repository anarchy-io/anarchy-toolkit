using Anarchy.Toolkit.Bootstrap.DependencyInjection.Module.Configuration.Entity;
using Anarchy.Toolkit.Bootstrap.Infrastructure.Entity.Configuration;
using Anarchy.Toolkit.Core.Telemetry;
using Anarchy.Toolkit.Core.Telemetry.Extensions.Microsoft.Extensions.DependencyInjection;
using Anarchy.Toolkit.Core.Telemetry.Extensions.System;
using Anarchy.Toolkit.Runtime.Web.Ui.Composition.Startup;
using Anarchy.Toolkit.Testing.Telemetry;
using AwesomeAssertions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System.Net;

namespace Anarchy.Toolkit.Tests.Unit.Runtime.Web.Ui.Composition.Startup;

public class UiWebAppStartupBaseTest
{
    // A Blazor package of this solution whose static web assets manifest includes _framework/blazor.web.js.
    private const string ApplicationName = "Anarchy.Toolkit.Runtime.Web.MockServer.Ui";

    private const string StartupMessage = "Application has started";

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Configure_ServesTheBlazorScript(bool mapsStaticAssetsItself)
    {
        await using var app = Build(ApplicationName, new TestUiOptions(MapsStaticAssetsItself: mapsStaticAssetsItself));
        await app.StartAsync(TestContext.Current.CancellationToken);

        var response = await app.GetTestClient().GetAsync("/_framework/blazor.web.js", TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Configure_WithMapsStaticAssetsOff_DoesNotServeTheBlazorScript()
    {
        await using var app = Build(ApplicationName, new TestUiOptions(MapsStaticAssets: false));
        await app.StartAsync(TestContext.Current.CancellationToken);

        var response = await app.GetTestClient().GetAsync("/_framework/blazor.web.js", TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Configure_WithoutEndpointsManifest_DoesNotThrow()
    {
        await using var app = Build(typeof(UiWebAppStartupBaseTest).Assembly.GetName().Name!, new TestUiOptions());

        await app.StartAsync(TestContext.Current.CancellationToken);

        var response = await app.GetTestClient().GetAsync("/_framework/blazor.web.js", TestContext.Current.CancellationToken);
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Configure_LogsStartupInformationOnceByDefault()
    {
        var logs = new InMemoryLoggerProvider();
        await using var app = Build(ApplicationName, new TestUiOptions(CallsLogStartupInformationAgain: true), logs);

        await app.StartAsync(TestContext.Current.CancellationToken);

        logs.Logs.Count(log => log.Message.Contains(StartupMessage, StringComparison.Ordinal)).Should().Be(1);
    }

    [Fact]
    public async Task Configure_WithLogsStartupInformationOff_DoesNotLogIt()
    {
        var logs = new InMemoryLoggerProvider();
        await using var app = Build(ApplicationName, new TestUiOptions(LogsStartupInformation: false), logs);

        await app.StartAsync(TestContext.Current.CancellationToken);

        logs.Logs.Should().NotContain(log => log.Message.Contains(StartupMessage, StringComparison.Ordinal));
    }

    private static WebApplication Build(string applicationName, TestUiOptions options, InMemoryLoggerProvider? logs = null)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ApplicationName = applicationName,
            EnvironmentName = "Testing",
        });
        builder.WebHost.UseTestServer().UseSetting(WebHostDefaults.StaticWebAssetsKey,
            Path.Combine(AppContext.BaseDirectory, $"{ApplicationName}.staticwebassets.runtime.json"));

        var startup = new TestUiStartup(builder.Environment, builder.Configuration, options);
        startup.ConfigureServices(builder.Services);
        builder.Services.AddCoreTelemetry();
        if (logs is not null)
        {
            // TestLoggingInitializer filters everything below Warning by default; the startup information is
            // informational, so allow it for the toolkit's category.
            builder.Logging.AddFilter(CoreTelemetry.InstrumentationName, LogLevel.Information);
            builder.Services.AddSingleton<ILoggerProvider>(logs);
        }

        var app = builder.Build();
        startup.Configure(app);
        return app;
    }

    public sealed class TestSettings : IAppSettings;

    public sealed class TestSettingsModule : ModuleAppSettingsBase<TestSettings>;

    private sealed record TestUiOptions(
        bool MapsStaticAssetsItself = false,
        bool MapsStaticAssets = true,
        bool LogsStartupInformation = true,
        bool CallsLogStartupInformationAgain = false);

    private sealed class TestUiStartup(IWebHostEnvironment environment, IConfiguration configuration, TestUiOptions options)
        : UiWebAppStartupBase<TestSettingsModule, TestSettings>(environment, configuration)
    {
        protected override string ApiName => "Test UI";

        protected override bool MapsStaticAssets => options.MapsStaticAssets;

        protected override bool LogsStartupInformation => options.LogsStartupInformation;

        protected override void ConfigureUiEndpoints(IEndpointRouteBuilder endpoints)
        {
            if (options.MapsStaticAssetsItself)
            {
                endpoints.MapStaticAssets();
            }
        }

        public override void Configure(IApplicationBuilder app)
        {
            base.Configure(app);
            if (options.CallsLogStartupInformationAgain)
            {
                LogStartupInformation(app, this.CalledFrom());
            }
        }
    }
}
