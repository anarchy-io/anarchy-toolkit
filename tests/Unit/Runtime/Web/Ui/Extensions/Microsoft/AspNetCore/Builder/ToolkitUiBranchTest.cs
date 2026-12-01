using Anarchy.Toolkit.Runtime.Web.Ui.Entity.Ui;
using Anarchy.Toolkit.Runtime.Web.Ui.Extensions.Microsoft.AspNetCore.Builder;
using Anarchy.Toolkit.Runtime.Web.Ui.Extensions.Microsoft.Extensions.DependencyInjection;
using AwesomeAssertions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.TestHost;
using System.Net;

namespace Anarchy.Toolkit.Tests.Unit.Runtime.Web.Ui.Extensions.Microsoft.AspNetCore.Builder;

public class ToolkitUiBranchTest
{
    private const string Path = "/admin";

    // A Blazor package of this solution whose static web assets manifests include _framework/blazor.web.js.
    private const string UiPackage = "Anarchy.Toolkit.Runtime.Web.MockServer.Ui";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task MapToolkitUiBranch_ServesTheBlazorScriptUnderThePath()
    {
        await using var app = await StartAsync();

        var response = await app.GetTestClient().GetAsync($"{Path}/_framework/blazor.web.js", Ct);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task MapToolkitUiBranch_WithMapStaticAssetsOff_DoesNotServeTheBlazorScript()
    {
        await using var app = await StartAsync(options => options.MapStaticAssets = false);

        var response = await app.GetTestClient().GetAsync($"{Path}/_framework/blazor.web.js", Ct);

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task MapToolkitUiBranch_RedirectsToTheTrailingSlash()
    {
        await using var app = await StartAsync();

        var response = await app.GetTestClient().GetAsync(Path, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.Redirect);
        response.Headers.Location!.ToString().Should().Be($"{Path}/");
    }

    [Fact]
    public async Task MapToolkitUiBranch_WithRedirectToTrailingSlashOff_DoesNotRedirect()
    {
        await using var app = await StartAsync(options => options.RedirectToTrailingSlash = false);

        var response = await app.GetTestClient().GetAsync(Path, Ct);

        response.StatusCode.Should().NotBe(HttpStatusCode.Redirect);
    }

    [Fact]
    public async Task MapToolkitUiBranch_IsolatesTheBranchRoutes()
    {
        await using var app = await StartAsync(options => options.ConfigureEndpoints = endpoints => endpoints.MapGet("/ping", () => "pong"));
        var client = app.GetTestClient();

        (await client.GetAsync($"{Path}/ping", Ct)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await client.GetAsync("/ping", Ct)).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task MapToolkitUiBranch_WithIsolateRoutesOff_ExposesTheBranchRoutesGlobally()
    {
        await using var app = await StartAsync(options => {
            options.IsolateRoutes = false;
            options.ConfigureEndpoints = endpoints => endpoints.MapGet("/ping", () => "pong");
        });

        (await app.GetTestClient().GetAsync("/ping", Ct)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    private static async Task<WebApplication> StartAsync(Action<UiBranchOptions>? configure = null)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Testing" });
        builder.WebHost.UseTestServer().UseToolkitUiStaticWebAssetsManifest(builder.Environment.ApplicationName, UiPackage);
        builder.Services.AddToolkitUi(ui => ui.UseRouting(new UiRoutingOptions { PathBase = Path }));

        var app = builder.Build();
        app.MapToolkitUiBranch<TestApp>(Path, options => {
            options.FallbackStaticWebAssets = [UiPackage];
            configure?.Invoke(options);
        });
        await app.StartAsync(Ct);
        return app;
    }

    public sealed class TestApp : ComponentBase;
}
