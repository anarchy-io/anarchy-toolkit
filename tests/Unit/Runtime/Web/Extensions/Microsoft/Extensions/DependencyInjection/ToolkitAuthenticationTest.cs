using Anarchy.Toolkit.Bootstrap.Infrastructure.Entity.Configuration;
using Anarchy.Toolkit.Bootstrap.Infrastructure.Entity.Configuration.Api;
using Anarchy.Toolkit.Runtime.Web.Entity.Security;
using Anarchy.Toolkit.Runtime.Web.Extensions.Microsoft.Extensions.DependencyInjection;
using Anarchy.Toolkit.Testing.Telemetry;
using AwesomeAssertions;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text;

namespace Anarchy.Toolkit.Tests.Unit.Runtime.Web.Extensions.Microsoft.Extensions.DependencyInjection;

public sealed class ToolkitAuthenticationTest : IDisposable
{
    private const string Issuer = "https://issuer.test";
    private static readonly SymmetricSecurityKey SigningKey = new(Encoding.UTF8.GetBytes(new string('k', 64)));

    private readonly TestTelemetry _telemetry = new();

    public void Dispose() => _telemetry.Dispose();

    [Theory]
    [InlineData("orders-api", HttpStatusCode.OK)]
    [InlineData("other-api", HttpStatusCode.Unauthorized)]
    public async Task Remote_WithAudiences_ValidatesTheAudience(string audience, HttpStatusCode expected)
    {
        await using var app = await StartAsync("QA", options => options.ValidAudiences.Add("orders-api"));

        (await GetAsync(app, SignedToken(audience))).Should().Be(expected);
    }

    [Fact]
    public async Task Remote_WithoutAudiences_IgnoresTheAudience()
    {
        await using var app = await StartAsync("QA");

        (await GetAsync(app, SignedToken("anything"))).Should().Be(HttpStatusCode.OK);
    }

    [Theory]
    [InlineData("QA", HttpStatusCode.Unauthorized)]
    [InlineData("Development", HttpStatusCode.OK)]
    public async Task UnsignedToken_IsAcceptedOnlyLocallyByDefault(string environment, HttpStatusCode expected)
    {
        await using var app = await StartAsync(environment);

        (await GetAsync(app, UnsignedToken())).Should().Be(expected);
    }

    [Fact]
    public async Task UnsignedToken_IsRejectedLocallyWhenNotAllowed()
    {
        await using var app = await StartAsync("Development", options => options.AllowUnsignedTokens = false);

        (await GetAsync(app, UnsignedToken())).Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task UnsignedToken_IsAcceptedRemotelyOnlyWhenExplicitlyAllowed()
    {
        await using var app = await StartAsync("QA", options => options.AllowUnsignedTokens = true);

        (await GetAsync(app, UnsignedToken())).Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task ConfigureEvents_RunsAfterTheToolkitHandlers()
    {
        var customRan = false;
        await using var app = await StartAsync("QA", options => options.ConfigureEvents = events =>
            events.OnTokenValidated = _ => {
                customRan = true;
                return Task.CompletedTask;
            });

        (await GetAsync(app, SignedToken("any"))).Should().Be(HttpStatusCode.OK);

        customRan.Should().BeTrue();
        _telemetry.Logs.Should().Contain(log => log.Message.Contains("JWT authentication succeeded", StringComparison.Ordinal));
    }

    [Fact]
    public async Task SchemeName_IsUsedForTheRegistration()
    {
        await using var app = await StartAsync("QA", options => options.SchemeName = "Partner");

        var schemes = app.Services.GetRequiredService<global::Microsoft.AspNetCore.Authentication.IAuthenticationSchemeProvider>();
        (await schemes.GetSchemeAsync("Partner")).Should().NotBeNull();
        (await GetAsync(app, SignedToken("any"), "Partner")).Should().Be(HttpStatusCode.OK);
    }

    private async Task<WebApplication> StartAsync(string environment, Action<ToolkitJwtOptions>? configure = null)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = environment });
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Services.AddSingleton(_telemetry.Telemetry);
        builder.Services.AddAuthorization();
        builder.Services.AddToolkitAuthentication(new TestSettings(), builder.Environment, configure);

        // Remote tokens are checked against a fixed key instead of the authority's metadata.
        builder.Services.PostConfigureAll<JwtBearerOptions>(options => {
            options.ConfigurationManager = new StaticConfigurationManager<OpenIdConnectConfiguration>(
                new OpenIdConnectConfiguration { Issuer = Issuer, SigningKeys = { SigningKey } });
        });

        var app = builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapGet("/me", (HttpContext context) => context.User.Identity?.Name ?? "")
            .RequireAuthorization(policy => policy.AddAuthenticationSchemes(
                configure is null ? JwtBearerDefaults.AuthenticationScheme : SchemeOf(configure)).RequireAuthenticatedUser());
        await app.StartAsync(TestContext.Current.CancellationToken);
        return app;
    }

    private static string SchemeOf(Action<ToolkitJwtOptions> configure)
    {
        var options = new ToolkitJwtOptions();
        configure(options);
        return options.SchemeName;
    }

    private static async Task<HttpStatusCode> GetAsync(WebApplication app, string token, string? _ = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/me");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var response = await app.GetTestClient().SendAsync(request, TestContext.Current.CancellationToken);
        return response.StatusCode;
    }

    private static string SignedToken(string audience) =>
        new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(Issuer, audience, [new Claim("sub", "client")],
            expires: DateTime.UtcNow.AddMinutes(5),
            signingCredentials: new SigningCredentials(SigningKey, SecurityAlgorithms.HmacSha256)));

    private static string UnsignedToken() =>
        new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(Issuer, "any", [new Claim("sub", "client")],
            expires: DateTime.UtcNow.AddMinutes(5)));

    private sealed class TestSettings : IAuthServiceAppSettings
    {
        public AuthServiceSettings AuthService { get; init; } = new() {
            Host = new Uri("https://auth.test/"),
            ClientId = "client",
            ClientSecretName = "secret"
        };
    }
}
