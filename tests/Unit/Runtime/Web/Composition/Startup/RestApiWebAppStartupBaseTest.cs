using Anarchy.Toolkit.Bootstrap.DependencyInjection.Module.Configuration.Entity;
using Anarchy.Toolkit.Bootstrap.Infrastructure.Entity.Configuration;
using Anarchy.Toolkit.Runtime.Web.Composition.Startup;
using Anarchy.Toolkit.Runtime.Web.Extensions.Microsoft.AspNetCore.Builder;
using Anarchy.Toolkit.Runtime.Web.Extensions.Microsoft.Extensions.DependencyInjection;
using Anarchy.Toolkit.Runtime.Web.Service.Host.ExceptionHandling;
using Anarchy.Toolkit.Runtime.Web.Service.Host.Middleware;
using Anarchy.Toolkit.Testing.Telemetry;
using AwesomeAssertions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System.Net;
using System.Security.Claims;
using System.Text.Encodings.Web;

namespace Anarchy.Toolkit.Tests.Unit.Runtime.Web.Composition.Startup;

public sealed class RestApiWebAppStartupBaseTest : IDisposable
{
    private const string Scheme = "Test";
    private readonly TestTelemetry _telemetry = new();

    public void Dispose() => _telemetry.Dispose();

    [Fact]
    public async Task Pipeline_WithACustomMapper_WritesItsResponse()
    {
        await using var app = await StartAsync(new StartupOptions(
            ConfigureServices: services => services.AddSingleton<IExceptionResponseMapper, TeapotMapper>()));

        var response = await app.GetTestClient().GetAsync("/rest-api-startup-test/fail", TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be((HttpStatusCode)StatusCodes.Status418ImATeapot);
        (await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).Should().Contain("teapot");
    }

    [Fact]
    public async Task Pipeline_OnBeforeEndpoints_SeesTheUserAndItsExceptionIsMapped()
    {
        string? seenUser = null;
        await using var app = await StartAsync(new StartupOptions(OnBeforeEndpoints: builder => builder.Use(async (context, next) => {
            seenUser = context.User.Identity?.Name;
            if (context.Request.Path.StartsWithSegments("/rest-api-startup-test/hook-fails"))
            {
                throw new InvalidOperationException("hook failed");
            }

            await next(context);
        })));

        var ok = await app.GetTestClient().GetAsync("/rest-api-startup-test/ok", TestContext.Current.CancellationToken);
        var failed = await app.GetTestClient().GetAsync("/rest-api-startup-test/hook-fails", TestContext.Current.CancellationToken);

        ok.StatusCode.Should().Be(HttpStatusCode.OK);
        seenUser.Should().Be(TestAuthenticationHandler.UserName);
        failed.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        _telemetry.Logs.Should().Contain(log => log.Message.Contains("hook-fails", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Pipeline_OnAfterRouting_RunsBeforeAuthentication()
    {
        string? userAfterRouting = "not called";
        Endpoint? endpoint = null;
        await using var app = await StartAsync(new StartupOptions(OnAfterRouting: builder => builder.Use(async (context, next) => {
            userAfterRouting = context.User.Identity?.Name;
            endpoint = context.GetEndpoint();
            await next(context);
        })));

        await app.GetTestClient().GetAsync("/rest-api-startup-test/ok", TestContext.Current.CancellationToken);

        userAfterRouting.Should().BeNull();
        endpoint.Should().NotBeNull();
    }

    [Fact]
    public async Task Pipeline_RestPipelineStep_SeesTheAuthenticatedUser()
    {
        string? seenUser = null;
        await using var app = await StartAsync(new StartupOptions(ConfigureServices: services =>
            services.AddToolkitRestPipelineStep(builder => builder.Use(async (context, next) => {
                seenUser = context.User.Identity?.Name;
                await next(context);
            }))));

        var response = await app.GetTestClient().GetAsync("/rest-api-startup-test/ok", TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        seenUser.Should().Be(TestAuthenticationHandler.UserName);
    }

    [Fact]
    public async Task Pipeline_RestPipelineSteps_RunInRegistrationOrderBeforeOnBeforeEndpoints()
    {
        var calls = new List<string>();
        await using var app = await StartAsync(new StartupOptions(
            ConfigureServices: services => services
                .AddToolkitRestPipelineStep(builder => builder.Use(Record("first")))
                .AddToolkitRestPipelineStep(builder => builder.Use(Record("second"))),
            OnBeforeEndpoints: builder => builder.Use(Record("override"))));

        await app.GetTestClient().GetAsync("/rest-api-startup-test/ok", TestContext.Current.CancellationToken);

        calls.Should().Equal("first", "second", "override");

        Func<HttpContext, RequestDelegate, Task> Record(string name) => (context, next) => {
            calls.Add(name);
            return next(context);
        };
    }

    [Fact]
    public async Task Pipeline_WithoutRestPipelineSteps_IsUnchanged()
    {
        await using var app = await StartAsync(new StartupOptions());

        var response = await app.GetTestClient().GetAsync("/rest-api-startup-test/ok", TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        app.Services.GetServices<ToolkitRestPipelineStep>().Should().BeEmpty();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Pipeline_RequestLogging_CanBeTurnedOff(bool enabled)
    {
        await using var app = await StartAsync(new StartupOptions(
            ConfigureServices: services => services.Configure<RequestLoggingOptions>(options => options.Enabled = enabled)));

        await app.GetTestClient().GetAsync("/rest-api-startup-test/ok", TestContext.Current.CancellationToken);

        _telemetry.Logs.Any(log => log.Message.Contains("Finished GET request", StringComparison.Ordinal))
            .Should().Be(enabled);
    }

    [Fact]
    public async Task Pipeline_RequestLogging_TracksColdStartsInTheRegisteredTracker()
    {
        const string metric = "logging_middleware.invoke_async.execution_time";
        await using var app = await StartAsync(new StartupOptions());

        await app.GetTestClient().GetAsync("/rest-api-startup-test/ok", TestContext.Current.CancellationToken);
        await app.GetTestClient().GetAsync("/rest-api-startup-test/ok", TestContext.Current.CancellationToken);
        app.Services.GetRequiredService<ColdStartTracker>().Reset();
        await app.GetTestClient().GetAsync("/rest-api-startup-test/ok", TestContext.Current.CancellationToken);

        _telemetry.Metrics.Named(metric).Select(recorded => recorded.Tags["cold_start"])
            .Should().Equal(true, false, true);
    }

    [Fact]
    public async Task ConfigureFrameworkServices_ReceivesTheMvcBuilder()
    {
        IMvcBuilder? builder = null;
        await using var app = await StartAsync(new StartupOptions(ConfigureFramework: mvc => builder = mvc));

        builder.Should().NotBeNull();
        app.Services.GetService<IExceptionResponseMapper>().Should().BeOfType<DefaultExceptionResponseMapper>();
    }

    [Theory]
    [InlineData("/health/instance")]
    [InlineData("/rest-api-startup-test/ok")]
    [InlineData("/rest-api-startup-test/fail")]
    [InlineData("/rest-api-startup-test/missing")]
    public async Task HandComposedPipeline_FromTheBlocks_AnswersLikeTheBundledStartup(string path)
    {
        await using var bundled = await StartAsync(new StartupOptions());
        await using var composed = await StartComposedAsync();

        var expected = await bundled.GetTestClient().GetAsync(path, TestContext.Current.CancellationToken);
        var actual = await composed.GetTestClient().GetAsync(path, TestContext.Current.CancellationToken);

        actual.StatusCode.Should().Be(expected.StatusCode);
        (await actual.Content.ReadAsStringAsync(TestContext.Current.CancellationToken))
            .Should().Be(await expected.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    private async Task<WebApplication> StartComposedAsync()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ApplicationName = typeof(RestApiWebAppStartupBaseTest).Assembly.GetName().Name,
            EnvironmentName = "Testing",
        });
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Services.AddSingleton(_telemetry.Telemetry);
        builder.Services.AddAuthentication(Scheme).AddScheme<AuthenticationSchemeOptions, TestAuthenticationHandler>(Scheme, null);
        Anarchy.Toolkit.Runtime.DependencyInjection.DiFactory<TestSettingsModule, TestSettings>
            .AddSettings(builder.Services, builder.Configuration, builder.Environment);
        Anarchy.Toolkit.Runtime.DependencyInjection.DiFactory<TestSettingsModule, TestSettings>.AddDefaults(builder.Services)
            .AddToolkitExceptionHandling()
            .AddCompressionProviders()
            .AddToolkitControllers()
            .AddToolkitNewtonsoft()
            .AddToolkitJsonOptions();

        var app = builder.Build();
        app.UseToolkitRestApiStaticFiles(app.Environment)
            .UseToolkitHealthEndpoints()
            .UseToolkitCommonMiddlewares(app.Environment)
            .UseToolkitLogging()
            .UseToolkitExceptionHandling()
            .UseToolkitEndpointsRest();
        await app.StartAsync(TestContext.Current.CancellationToken);
        return app;
    }

    private async Task<WebApplication> StartAsync(StartupOptions options)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ApplicationName = typeof(RestApiWebAppStartupBaseTest).Assembly.GetName().Name,
            EnvironmentName = "Testing", // outside Development the container is not validated on build
        });
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();

        var startup = new TestRestApiStartup(builder.Environment, builder.Configuration, options);
        builder.Services.AddSingleton(_telemetry.Telemetry);
        builder.Services.AddAuthentication(Scheme).AddScheme<AuthenticationSchemeOptions, TestAuthenticationHandler>(Scheme, null);
        startup.ConfigureServices(builder.Services);

        var app = builder.Build();
        startup.Configure(app);
        await app.StartAsync(TestContext.Current.CancellationToken);
        return app;
    }

    private sealed record StartupOptions(
        Action<IServiceCollection>? ConfigureServices = null,
        Action<IMvcBuilder>? ConfigureFramework = null,
        Action<IApplicationBuilder>? OnAfterRouting = null,
        Action<IApplicationBuilder>? OnBeforeEndpoints = null);

    public sealed class TestSettings : IAppSettings;

    public sealed class TestSettingsModule : ModuleAppSettingsBase<TestSettings>;

    private sealed class TestRestApiStartup(IWebHostEnvironment environment, IConfiguration configuration, StartupOptions options)
        : RestApiWebAppStartupBase<TestSettingsModule, TestSettings>(environment, configuration)
    {
        protected override string ApiName => "Test API";

        protected override IServiceCollection ConfigureWebCustomServices(IServiceCollection services)
        {
            options.ConfigureServices?.Invoke(services);
            return base.ConfigureWebCustomServices(services);
        }

        protected override void ConfigureFrameworkServices(IServiceCollection services, IMvcBuilder mvcBuilder) =>
            options.ConfigureFramework?.Invoke(mvcBuilder);

        protected override void OnAfterRouting(IApplicationBuilder app) => options.OnAfterRouting?.Invoke(app);

        protected override void OnBeforeEndpoints(IApplicationBuilder app) => options.OnBeforeEndpoints?.Invoke(app);
    }

    private sealed class TeapotMapper : IExceptionResponseMapper
    {
        public ExceptionResponse Map(HttpContext context, Exception exception) =>
            new(StatusCodes.Status418ImATeapot, new { kind = "teapot" });
    }

    private sealed class TestAuthenticationHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        public const string UserName = "alice";

        protected override Task<AuthenticateResult> HandleAuthenticateAsync() =>
            Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(
                new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, UserName)], Scheme.Name)), Scheme.Name)));
    }
}

[ApiController]
[Route("rest-api-startup-test")]
public sealed class RestApiStartupTestController : ControllerBase
{
    [HttpGet("ok")]
    public IActionResult Ok_() => Ok();

    [HttpGet("hook-fails")]
    public IActionResult HookFails() => Ok();

    [HttpGet("fail")]
    public IActionResult Fail() => throw new ApplicationException("controller failed");
}
