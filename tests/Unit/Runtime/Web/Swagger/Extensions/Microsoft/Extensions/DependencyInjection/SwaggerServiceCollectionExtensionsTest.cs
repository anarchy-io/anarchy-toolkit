using Anarchy.Toolkit.Bootstrap.Infrastructure.Entity.Configuration;
using Anarchy.Toolkit.Bootstrap.Infrastructure.Entity.Configuration.Api;
using Anarchy.Toolkit.Runtime.Web.Swagger.Entity;
using Anarchy.Toolkit.Runtime.Web.Swagger.Extensions.Microsoft.AspNetCore.Builder;
using Anarchy.Toolkit.Runtime.Web.Swagger.Extensions.Microsoft.Extensions.DependencyInjection;
using AwesomeAssertions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.OpenApi;
using System.Net;
using System.Text.Json;

namespace Anarchy.Toolkit.Tests.Unit.Runtime.Web.Swagger.Extensions.Microsoft.Extensions.DependencyInjection;

public class SwaggerServiceCollectionExtensionsTest
{
    private sealed class AuthSettings : IAuthServiceAppSettings
    {
        public AuthServiceSettings AuthService { get; init; } = new()
        {
            Host = new Uri("https://auth.example.local/"),
            ClientId = "orders",
            ClientSecretName = "orders-secret"
        };
    }

    private sealed class PlainSettings : IAppSettings;

    private static async Task<WebApplication> StartAsync(IAppSettings settings,
                                                         Action<ToolkitSwaggerOptions>? configure = null,
                                                         string? environmentName = null)
    {
        var builder = WebApplication.CreateBuilder();
        if (environmentName is not null)
        {
            builder.Environment.EnvironmentName = environmentName;
        }

        builder.WebHost.UseTestServer();
        builder.Services.AddControllers();
        builder.Services.AddToolkitSwagger("Orders API", settings, builder.Environment, ["orders:read"], titlePrefix: "[Orders]");
        if (configure is not null)
        {
            builder.Services.Configure(configure);
        }

        var app = builder.Build();
        app.MapControllers();
        await app.StartAsync(TestContext.Current.CancellationToken);
        return app;
    }

    [Fact]
    public void AddToolkitSwagger_RegistersTheStartupFilterOnce_AndNotWhenTheAppPlacesSwaggerItself()
    {
        var bundled = new ServiceCollection()
            .AddToolkitSwagger("Orders API", new PlainSettings(), new HostingEnvironmentStub())
            .AddToolkitSwagger("Orders API", new PlainSettings(), new HostingEnvironmentStub());
        var placed = new ServiceCollection()
            .AddToolkitSwagger("Orders API", new PlainSettings(), new HostingEnvironmentStub(), addToPipeline: false);

        bundled.Count(d => d.ServiceType == typeof(global::Microsoft.AspNetCore.Hosting.IStartupFilter)).Should().Be(1);
        placed.Count(d => d.ServiceType == typeof(global::Microsoft.AspNetCore.Hosting.IStartupFilter)).Should().Be(0);
    }

    [Fact]
    public async Task UseToolkitSwagger_PlacedByTheApp_ServesSwaggerOnce()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddControllers();
        builder.Services.AddToolkitSwagger("Orders API", new PlainSettings(), builder.Environment, addToPipeline: false);
        var app = builder.Build();
        app.UseToolkitSwagger(app.Environment, "Orders API").UseToolkitSwagger(app.Environment, "Orders API");
        app.MapControllers();
        await using var _ = app;
        await app.StartAsync(TestContext.Current.CancellationToken);

        var root = await app.GetTestClient().GetAsync("/", TestContext.Current.CancellationToken);
        var json = await app.GetTestClient().GetAsync("swagger/spec/swagger.json", TestContext.Current.CancellationToken);

        root.StatusCode.Should().Be(HttpStatusCode.Redirect);
        json.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    private sealed class HostingEnvironmentStub : global::Microsoft.Extensions.Hosting.IHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Development";
        public string ApplicationName { get; set; } = "Test";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public global::Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; } =
            new global::Microsoft.Extensions.FileProviders.NullFileProvider();
    }

    [Fact]
    public async Task AddToolkitSwagger_ServesTheDocumentWithTheOAuth2SchemeAndRedirectsTheRoot()
    {
        await using var app = await StartAsync(new AuthSettings());
        var client = app.GetTestClient();

        var json = await client.GetStringAsync("swagger/spec/swagger.json", TestContext.Current.CancellationToken);
        var root = await client.GetAsync("/", TestContext.Current.CancellationToken);
        var ui = await client.GetStringAsync("swagger/index.html", TestContext.Current.CancellationToken);

        json.Should().Contain("\"openapi\": \"3.2").And.Contain("[Orders] Orders API").And.Contain("https://auth.example.local/connect/token")
            .And.Contain("orders:read").And.Contain("1.0.1").And.Contain("UNLICENSED");
        root.StatusCode.Should().Be(HttpStatusCode.Redirect);
        root.Headers.Location!.ToString().Should().Be("swagger");
        ui.Should().Contain("<title>[Orders] Orders API</title>").And.Contain("css/swagger-theme.css");
    }

    [Fact]
    public async Task AddToolkitSwagger_UsesConfiguredMetadataAndTokenUrl()
    {
        await using var app = await StartAsync(new AuthSettings(), options => {
            options.DocumentName = "public";
            options.DocumentVersion = "2.0";
            options.LicenseName = "Example license";
            options.OAuthTokenUrl = new Uri("https://identity.example.test/token");
        });
        var client = app.GetTestClient();

        var json = await client.GetStringAsync("swagger/public/swagger.json", TestContext.Current.CancellationToken);
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        root.GetProperty("info").GetProperty("version").GetString().Should().Be("2.0");
        root.GetProperty("info").GetProperty("license").GetProperty("name").GetString().Should().Be("Example license");
        var flow = root.GetProperty("components").GetProperty("securitySchemes").GetProperty("oauth2")
            .GetProperty("flows").GetProperty("clientCredentials");
        flow.GetProperty("tokenUrl").GetString().Should().Be("https://identity.example.test/token");
        flow.GetProperty("scopes").GetProperty("orders:read").GetString().Should().BeEmpty();
        var ui = await client.GetStringAsync("swagger/index.js", TestContext.Current.CancellationToken);
        ui.Should().Contain("public/swagger.json");
        (await client.GetAsync("swagger/spec/swagger.json", TestContext.Current.CancellationToken)).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task AddToolkitSwagger_UsesExplicitOAuthFlowsWithoutAuthSettings()
    {
        await using var app = await StartAsync(new PlainSettings(), options => {
            options.OAuthFlows = new OpenApiOAuthFlows
            {
                AuthorizationCode = new OpenApiOAuthFlow
                {
                    AuthorizationUrl = new Uri("https://identity.example.test/authorize"),
                    TokenUrl = new Uri("https://identity.example.test/token"),
                    Scopes = new Dictionary<string, string> { ["catalog:read"] = "Read catalog" }
                }
            };
        });

        var json = await app.GetTestClient().GetStringAsync("swagger/spec/swagger.json", TestContext.Current.CancellationToken);
        using var document = JsonDocument.Parse(json);
        var flows = document.RootElement.GetProperty("components").GetProperty("securitySchemes").GetProperty("oauth2").GetProperty("flows");
        var flow = flows.GetProperty("authorizationCode");
        flow.GetProperty("authorizationUrl").GetString().Should().Be("https://identity.example.test/authorize");
        flow.GetProperty("tokenUrl").GetString().Should().Be("https://identity.example.test/token");
        flow.GetProperty("scopes").GetProperty("catalog:read").GetString().Should().Be("Read catalog");
        flows.TryGetProperty("clientCredentials", out _).Should().BeFalse();
    }

    [Fact]
    public async Task AddToolkitSwagger_TokenUrlEnablesClientCredentialsWithoutAuthSettings()
    {
        await using var app = await StartAsync(new PlainSettings(),
            options => options.OAuthTokenUrl = new Uri("https://identity.example.test/token"));

        var json = await app.GetTestClient().GetStringAsync("swagger/spec/swagger.json", TestContext.Current.CancellationToken);
        using var document = JsonDocument.Parse(json);
        var flow = document.RootElement.GetProperty("components").GetProperty("securitySchemes").GetProperty("oauth2")
            .GetProperty("flows").GetProperty("clientCredentials");
        flow.GetProperty("tokenUrl").GetString().Should().Be("https://identity.example.test/token");
        flow.GetProperty("scopes").GetProperty("orders:read").GetString().Should().BeEmpty();
    }

    [Theory]
    [InlineData("testing", true)]
    [InlineData("Production", false)]
    public async Task AddToolkitSwagger_RestrictsUiButNotDocumentByEnvironment(string environmentName, bool uiAvailable)
    {
        await using var app = await StartAsync(new PlainSettings(), options => options.UiEnvironments = ["Testing"], environmentName);
        var client = app.GetTestClient();

        var ui = await client.GetAsync("swagger/index.html", TestContext.Current.CancellationToken);
        var root = await client.GetAsync("/", TestContext.Current.CancellationToken);
        var document = await client.GetAsync("swagger/spec/swagger.json", TestContext.Current.CancellationToken);
        ui.StatusCode.Should().Be(uiAvailable ? HttpStatusCode.OK : HttpStatusCode.NotFound);
        root.StatusCode.Should().Be(uiAvailable ? HttpStatusCode.Redirect : HttpStatusCode.NotFound);
        document.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task AddToolkitSwaggerGen_WithManuallyComposedPipeline_UsesOptionsRegisteredBeforeIt()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddControllers();
        builder.Services.Configure<ToolkitSwaggerOptions>(options => {
            options.DocumentName = "custom";
            options.UiEnvironments = [];
        });
        builder.Services.AddToolkitSwaggerGen("Orders API", new PlainSettings(), builder.Environment);

        await using var app = builder.Build();
        app.UseToolkitSwagger(builder.Environment, "Orders API");
        app.MapControllers();
        await app.StartAsync(TestContext.Current.CancellationToken);
        var client = app.GetTestClient();

        (await client.GetAsync("swagger/custom/swagger.json", TestContext.Current.CancellationToken)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await client.GetAsync("swagger/index.html", TestContext.Current.CancellationToken)).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task AddToolkitSwagger_DeclaresNoSchemeWithoutAuthSettings()
    {
        await using var app = await StartAsync(new PlainSettings());

        var json = await app.GetTestClient().GetStringAsync("swagger/spec/swagger.json", TestContext.Current.CancellationToken);

        json.Should().NotContain("oauth2").And.Contain("None");
    }

    [Theory]
    [InlineData("css/swagger-colors.css")]
    [InlineData("css/swagger-theme.css")]
    [InlineData("js/swagger-theme.js")]
    public async Task AddToolkitSwagger_ServesTheEmbeddedThemeAssets(string path)
    {
        await using var app = await StartAsync(new PlainSettings());

        var response = await app.GetTestClient().GetAsync(path, TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task AddToolkitSwagger_ThemeControlFollowsTheSystemPreferenceWithExplicitOverrides()
    {
        await using var app = await StartAsync(new PlainSettings());

        var script = await app.GetTestClient().GetStringAsync("js/swagger-theme.js", TestContext.Current.CancellationToken);
        var stylesheet = await app.GetTestClient().GetStringAsync("css/swagger-theme.css", TestContext.Current.CancellationToken);

        // The three-state control reuses Swagger UI's own topbar toggle instead of adding a node to its React tree.
        script.Should().Contain("prefers-color-scheme: dark").And.Contain(".dark-mode-toggle button")
            .And.Contain("localStorage.removeItem(key)").And.Contain("stopImmediatePropagation");
        stylesheet.Should().Contain(".dark-mode-toggle button").And.NotContain(".swagger-theme-mode");
    }
}
