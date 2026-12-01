namespace Anarchy.Toolkit.Automation.Core.Template;

/// <summary>
/// An interactive-server Blazor UI on <c>UiWebAppStartupBase</c>: cookie-session login against a fake auth service
/// in local environments (the configured one elsewhere), and an authorized home page.
/// </summary>
internal static class UiTemplate
{
    /// <summary>
    /// The project files, keyed by path relative to the project directory.
    /// </summary>
    public static IReadOnlyDictionary<string, string> Render(ApplicationContext context)
    {
        var app = context.App;
        var ns = context.Namespace;
        var title = $"{app.Name} UI";
        var https = ApplicationTemplates.PortsOf(context).Https;
        var files = new Dictionary<string, string> {
            [$"{context.ProjectName}.csproj"] = ApplicationTemplates.Project("Microsoft.NET.Sdk.Web", context, exe: true),
            [$"Composition/{context.StartupName}.cs"] = $$"""
                using {{context.ModuleNamespace}};
                using {{context.SettingsNamespace}};
                using {{ns}}.Runtime.FakeAuth;
                using {{ns}}.Ui.Template;
                using Anarchy.Toolkit.Bootstrap.DependencyInjection.Module.Configuration;
                using Anarchy.Toolkit.Bootstrap.Extensions.Microsoft.Extensions.Hosting;
                using Anarchy.Toolkit.Core.Extensions.Microsoft.Extensions.DependencyInjection;
                using Anarchy.Toolkit.Runtime.Web.Ui.Core.Entity.Ui;
                using Anarchy.Toolkit.Runtime.Web.Ui.Entity.Ui;
                using Anarchy.Toolkit.Runtime.Web.Ui.Composition.Startup;
                using Anarchy.Toolkit.Runtime.Web.Ui.Extensions.Microsoft.AspNetCore.Routing;

                namespace {{ns}}.Composition;

                public sealed class {{context.StartupName}}(IWebHostEnvironment environment, IConfiguration configuration)
                    : UiWebAppStartupBase<ModuleAppSettings, AppSettings>(environment, configuration)
                {
                    protected override string ApiName => "{{title}}";

                    /// <summary>
                    /// Opts into the cookie session (off by default). Sessions target the host's own environment. List further environments, with the downstream API URLs
                    /// of each, to let local users pick one at login.
                    /// </summary>
                    /// <remarks>
                    /// Locally, users sign in against <see cref="FakeAuthEndpointRouteBuilderExtension"/>, which accepts any credentials. Authentication is
                    /// yours to implement: point <c>AuthServiceBaseUrl</c> at your OAuth service and delete the fake.
                    /// </remarks>
                    protected override UiAuthenticationOptions GetUiAuthenticationOptions()
                    {
                        var settings = Configuration.Get<AppSettings>() ?? new AppSettings();
                        var authService = Environment.IsLocal() ? FakeAuthEndpointRouteBuilderExtension.BaseUrl : settings.AuthServiceBaseUrl;

                        return new UiAuthenticationOptions {
                            Scope = settings.Scope,
                            Environments = [
                                new UiEnvironment(Environment.EnvironmentName, authService, new Dictionary<string, Uri>())
                            ]
                        };
                    }

                    protected override IServiceCollection ConfigureWebCustomServices(IServiceCollection services) =>
                        base.ConfigureWebCustomServices(services)
                            .UseModule(new ModuleLibConfiguration<ModuleAppSettings, AppSettings>(), Configuration, Environment);

                    protected override void ConfigureUiEndpoints(IEndpointRouteBuilder endpoints)
                    {
                        if (Environment.IsLocal()) endpoints.MapFakeAuthEndpoints();

                        endpoints.MapToolkitUiComponents<global::{{ns}}.Ui.Template.App>();
                    }
                }

                """,
            ["Composition/DependencyInjection/ModuleAppSettings.cs"] = $"""
                using {ns}.Infrastructure.Entity.Configuration;
                using Anarchy.Toolkit.Bootstrap.DependencyInjection.Module.Configuration.Entity;

                namespace {ns}.Composition.DependencyInjection;

                public sealed class ModuleAppSettings : ModuleAppSettingsBase<AppSettings>;

                """,
            ["Infrastructure/Entity/Configuration/AppSettings.cs"] = $$"""
                using Anarchy.Toolkit.Bootstrap.Infrastructure.Entity.Configuration;
                using System.ComponentModel.DataAnnotations;

                namespace {{ns}}.Infrastructure.Entity.Configuration;

                public sealed class AppSettings : IAppSettings
                {
                    /// <summary>
                    /// The OAuth service users sign in against with their client credentials outside local environments; locally,
                    /// the fake in <c>Runtime/FakeAuth</c> stands in for it.
                    /// </summary>
                    [Required] public Uri AuthServiceBaseUrl { get; init; } = new("https://auth.example.local/");

                    /// <summary>
                    /// The scope requested at login; empty grants every scope allowed for the client.
                    /// </summary>
                    public string? Scope { get; init; }
                }

                """,
            ["Runtime/FakeAuth/FakeAuthEndpointRouteBuilderExtension.cs"] = $$"""
                using Microsoft.AspNetCore.Mvc;

                namespace {{ns}}.Runtime.FakeAuth;

                /// <summary>
                /// A fake OAuth token endpoint, mapped in local environments only, so the UI's login works without an auth service. It accepts any client
                /// credentials and issues opaque tokens nothing validates.
                /// </summary>
                /// <remarks>
                /// Not authentication: you are responsible for implementing your own. Point <c>AuthServiceBaseUrl</c> at your OAuth service (it must issue
                /// client-credentials tokens at <c>connect/token</c>) and delete this file.
                /// </remarks>
                public static class FakeAuthEndpointRouteBuilderExtension
                {
                    /// <summary>The fake auth service's base URL: this host's local HTTPS port.</summary>
                    public static readonly Uri BaseUrl = new("https://localhost:{{https}}/fake/auth/");

                    extension(IEndpointRouteBuilder endpoints)
                    {
                        public IEndpointRouteBuilder MapFakeAuthEndpoints()
                        {
                            endpoints.MapPost("fake/auth/connect/token", IssueToken)
                                .AllowAnonymous()
                                .DisableAntiforgery()
                                .ExcludeFromDescription();

                            return endpoints;
                        }
                    }

                    private static IResult IssueToken(
                        [FromForm(Name = "client_id")] string? clientId,
                        [FromForm(Name = "client_secret")] string? clientSecret) =>
                        string.IsNullOrWhiteSpace(clientId) || string.IsNullOrWhiteSpace(clientSecret)
                            ? Results.Json(new { error = "invalid_client" }, statusCode: StatusCodes.Status401Unauthorized)
                            : Results.Json(new Dictionary<string, object> {
                                ["access_token"] = "fake-" + Guid.NewGuid().ToString("N"),
                                ["token_type"] = "Bearer",
                                ["expires_in"] = 3600
                            });
                }

                """,
            ["Ui/Template/_Imports.razor"] = $"""
                @using global::{ns}.Ui.Template.Component.Layout
                @using Anarchy.Toolkit.Runtime.Web.Ui.Presentation.Presenter
                @using Anarchy.Toolkit.Runtime.Web.Ui.Template.Component.Json
                @using Anarchy.Toolkit.Runtime.Web.Ui.Template.Component.Layout
                @using Anarchy.Toolkit.Runtime.Web.Ui.Template.Component.Session
                @using Anarchy.Toolkit.Runtime.Web.Ui.Template.Component.Shared
                @using Microsoft.AspNetCore.Authorization
                @using Microsoft.AspNetCore.Components
                @using Microsoft.AspNetCore.Components.Authorization
                @using Microsoft.AspNetCore.Components.Routing
                @using Microsoft.AspNetCore.Components.Web

                """,
            ["Ui/Template/App.razor"] = """
                <!DOCTYPE html>
                <html lang="en">
                <head>
                    <meta charset="utf-8" />
                    <UiHeadAssets />
                    <HeadOutlet @rendermode="@(new InteractiveServerRenderMode(prerender: false))" />
                </head>
                <body>
                    <Routes />
                    <UiBodyScripts />
                </body>
                </html>

                """,
            ["Ui/Template/Routes.razor"] = $$"""
                @rendermode @(new InteractiveServerRenderMode(prerender: false))

                <Router AppAssembly="@typeof(App).Assembly">
                    <Found Context="routeData">
                        <AuthorizeRouteView RouteData="@routeData" DefaultLayout="@typeof(MainLayout)">
                            <NotAuthorized>
                                <RedirectToLogin />
                            </NotAuthorized>
                        </AuthorizeRouteView>
                        <FocusOnNavigate RouteData="@routeData" Selector="main h1" />
                    </Found>
                    <NotFound>
                        <PageTitle>{{title}} / Not found</PageTitle>
                        <MainLayout>
                            <h1>Page not found</h1>
                            <p>Sorry, there's nothing at this address.</p>
                        </MainLayout>
                    </NotFound>
                </Router>

                """,
            ["Ui/Template/Component/Layout/MainLayout.razor"] = $$"""
                @inherits LayoutComponentBase

                @inject BasePresenter Presenter

                <div class="layout">
                    <header class="navbar-shell">
                        <nav class="navbar">
                            <div class="navbar-content">
                                <div class="navbar-brand">
                                    <a href="@Presenter.GetUiRoute()"><img class="navbar-logo" src="@Presenter.GetRoute("images/logo-dark.png")" alt="Anarchy I/O" /></a>
                                    <h1><a href="@Presenter.GetUiRoute()">{{title}}</a></h1>
                                </div>
                                <ul class="navbar-nav">
                                    <li><SessionBadge /></li>
                                    <li><ThemeToggle /></li>
                                </ul>
                            </div>
                        </nav>

                        <NotificationHost />
                    </header>

                    <main class="main-content">
                        @Body
                    </main>

                    <JsonModalHost />
                </div>

                """,
            ["Ui/Template/Component/Pages/Root.razor"] = """
                @page "/"

                <RootRedirect />

                """,
            ["Ui/Template/Component/Pages/Login.razor"] = $$"""
                @page "/ui/login"
                @layout LoginLayout

                <PageTitle>{{title}} / Login</PageTitle>

                <LoginForm Title="{{title}}" />

                """,
            ["Ui/Template/Component/Pages/Logout.razor"] = """
                @page "/ui/logout"

                <LogoutRedirect />

                """,
            ["Ui/Template/Component/Pages/Home.razor"] = $$"""
                @page "/ui"
                @attribute [Authorize]

                <PageTitle>{{title}}</PageTitle>

                <h1>{{title}}</h1>
                <p>Signed in. Add your pages under <code>Ui/Template/Component/Pages</code>.</p>
                <p>Locally, any client ID and secret sign you in through the fake auth service in <code>Runtime/FakeAuth</code>: implementing real authentication is up to you.</p>

                """
        };
        foreach (var (path, content) in WebEntryPointTemplates.Render(context)) files.Add(path, content);
        return files;
    }
}
