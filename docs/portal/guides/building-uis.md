# Building UIs

`Anarchy.Toolkit.Runtime.Web.Ui` provides a generic UI host: an interactive-server Blazor application that runs without a login, with an opt-in cookie session where users sign in with OAuth client credentials and the UI calls downstream APIs on their behalf. Everything domain-specific (APIs, pages and environment URLs) is supplied by the application. The examples below build an administration UI for a user-management API.

[`samples/Samples.Ui`](https://github.com/anarchy-io/anarchy-toolkit/tree/main/samples/Samples.Ui) is a runnable example of the features described in this guide.

## Hosting

Interactive-server Blazor maintains a persistent connection and is not supported by the toolkit's API Gateway Lambda scaffold. Run it as a long-lived process on AWS EC2 or ECS, or on Azure Virtual Machines or Azure Container Apps. Enable WebSockets and configure connection affinity or an appropriate shared backplane when scaling to multiple instances. A scaffolded UI has a single `EntryPoint`: simplified (the default) runs the local web host on loopback; extended (`scaffold ui <Name> --container`, or "Extended (container support)" in the wizard) runs the container host on `PORT` (default 3000). `ASPNETCORE_ENVIRONMENT` and `DOTNET_ENVIRONMENT` select configuration separately from the hosting mode. The container host trusts forwarded headers from its upstream network, so restrict access to trusted proxies or customize the configuration.

## What you get

| Piece | Where | What it does |
|---|---|---|
| `AddToolkitUi` / `ToolkitUiBuilder` | `Composition`, `Extensions/Microsoft/Extensions/DependencyInjection` | Razor components, interactive server mode, presenters and routing options; `AddCookieSession` adds the cookie session, cascading auth state and `LoginPresenter`. |
| `UseToolkitUi` / `MapToolkitUi` | `Extensions/Microsoft/AspNetCore/Builder` | Static assets and antiforgery; the login/logout endpoints when the cookie session is on. |
| `UiWebAppStartupBase<TAppSettingsDiModule, TAppSettings>` | `Composition/Startup` | Thin startup wrapper over the above, plus the toolkit common middlewares; session opt-in through `GetUiAuthenticationOptions` and add-ons through `ConfigureUi`. |
| `UiAuthenticationOptions` | `Entity/Ui` | Cookie settings, login/logout/home paths, OAuth `Scope`, and the `Environments` a session can target. |
| `UiRoutingOptions` | `Entity/Ui` | Route prefixes and the optional `/{environment}` link prefix, for hosts served behind an API gateway stage. |
| `UiEnvironment` / `IUiEnvironmentCatalog` | `Core/Entity/Ui`, `Core/Service/Ui` | Auth service URL and named downstream API URLs per environment. |
| `IUiSessionContext` | `Core/Service/Ui/Session` | Access token, client name and target environment of the signed-in user. |
| `UiApiClientBase` + `AddToolkitUiApiHttpClient` | `Infrastructure/Http/Client`, `Extensions/Microsoft/Extensions/DependencyInjection` | Bearer-authenticated JSON/GraphQL calls to the session's environment; failures raise `DownstreamHttpRequestException` with a readable body. |
| `NotificationService`, `JsonModalState`, `PaginationState` | `Presentation/Service`, `Presentation/Model` | Circuit-scoped notifications and JSON modal, client-side pagination. |
| Components | `Template/Component` | `LoginForm`, `RedirectToLogin`, `RootRedirect`, `LogoutRedirect`, `SessionBadge`, `NotificationHost`, `JsonModalHost`, `JsonViewLink`, `JsonObjectProperties`, `ConfirmationModal`, `TypedConfirmationModal`, `Pagination`, `TablePaginationFooter`, `EnvironmentPill`, `UiHeadAssets`, `UiBodyScripts`, `LoginLayout`. |
| `toolkit-ui.css`, `toolkit-ui.js` | `wwwroot` (embedded) | Styles for the components above, layered on the consumer's theme stylesheet; scroll-edge shadows for wide tables. |

## Wiring a UI

The UI is a core plus opt-in add-ons. The core (`AddToolkitUi`) needs no login, no environment catalog and no startup base, so it runs on a plain `WebApplication`:

```csharp
var builder = WebApplication.CreateBuilder(args);
builder.Services.AddToolkitUi();

var app = builder.Build();
app.UseToolkitUi();       // toolkit + embedded UI static files, antiforgery
app.MapToolkitUi();       // session endpoints only when the cookie session is on
app.MapToolkitUiStaticAssets();     // MapStaticAssets: serves _framework/blazor.web.js on .NET 10
app.MapToolkitUiComponents<App>();  // MapRazorComponents<App>().AddInteractiveServerRenderMode()
app.Run();
```

Components such as `ThemeToggle`, `JsonViewLink`, `JsonModalHost`, `Pagination` and `NotificationHost` work as they are. The session components (`LoginForm`, `SessionBadge`, `RootRedirect`, `RedirectToLogin`) and `UiApiClientBase` need the cookie session add-on:

```csharp
builder.Services.AddToolkitUi(ui => ui
    .UseRouting(new UiRoutingOptions { EnableEnvironmentNamePathPrefix = true })
    .AddCookieSession(new UiAuthenticationOptions { Scope = "UserApi:Admin", Environments = [/* ... */] }));
```

To mount the UI under a sub-path, call `app.MapToolkitUiBranch<App>("/admin")` and set `UiRoutingOptions.PathBase = "/admin"` (through `ui.UseRouting(...)`) so links and `<base href>` resolve under it. The branch redirects `/admin` to `/admin/`, keeps its endpoints out of the host's global route table, runs the toolkit static files, routing and antiforgery, and maps the static assets and the components; turn any step off through `UiBranchOptions` (`RedirectToTrailingSlash`, `IsolateRoutes`, `MapStaticAssets`), add endpoints with `ConfigureEndpoints`, and list `FallbackStaticWebAssets` when the host may have no manifest of its own (the mock server UI passes its package name). The lower-level route still works: `UseToolkitUi()` inside `app.Map("/admin", branch => ...)`.

With a session, add `UseRouting()`, `UseAuthentication()` and `UseAuthorization()` before `UseToolkitUi()`.

`UiWebAppStartupBase` wraps the same pieces for toolkit hosts. The session is off by default; return options from `GetUiAuthenticationOptions` to opt in, and override `ConfigureUi(ToolkitUiBuilder)` for further add-ons:

```csharp
public class UserAdminStartup(IWebHostEnvironment environment, IConfiguration configuration)
    : UiWebAppStartupBase<ModuleAppSettings, AppSettings>(environment, configuration)
{
    protected override string ApiName => "User Admin";

    protected override UiAuthenticationOptions GetUiAuthenticationOptions() => new() {
        Scope = "UserApi:Admin",
        Environments = [
            new UiEnvironment("Development", new Uri("http://localhost:6001/"),
                new Dictionary<string, Uri> { ["UserApi"] = new("https://localhost:5005") }),
            new UiEnvironment("Testing", new Uri("https://auth.testing.example.com/"),
                new Dictionary<string, Uri> { ["UserApi"] = new("https://users.testing.example.com/") }),
        ]
    };

    protected override IServiceCollection ConfigureWebCustomServices(IServiceCollection services)
    {
        base.ConfigureWebCustomServices(services)
            .AddToolkitUiApiHttpClient(TimeSpan.FromSeconds(30));

        return services.AddScoped<IUserApiClient, UserApiClient>();
    }

    protected override void ConfigureUiEndpoints(IEndpointRouteBuilder endpoints)
    {
        endpoints.MapToolkitUiComponents<App>();
    }
}
```

The login (`POST /endpoint/auth/login`, antiforgery-protected) and logout (`GET /endpoint/auth/logout`) endpoints are mapped for you, and so are the static assets: after `ConfigureUiEndpoints`, the base calls `MapToolkitUiStaticAssets()` (`MapStaticAssets`, which serves `_framework/blazor.web.js`) unless your override already did, and skips it when the host has no static web assets endpoints manifest; override `MapsStaticAssets => false` to opt out. Once the pipeline is configured the base also logs the environment and `RUNTIME_HOST` at startup (`LogStartupInformation`, when `AppTelemetry` is registered); override `LogsStartupInformation => false` to opt out. Calling `LogStartupInformation` yourself as well logs only once. Locally, the login form lets the user select any catalog environment; deployed hosts always use their own environment, so it must be in the catalog.

A downstream client only names the API and the route:

```csharp
public class UserApiClient(IHttpClientFactory factory, IUiSessionContext session, IUiEnvironmentCatalog catalog, AppTelemetry telemetry)
    : UiApiClientBase(factory, session, catalog, telemetry), IUserApiClient
{
    public async Task<UserOutput> GetUserAsync(string id) =>
        await SendAsync<UserOutput>(HttpMethod.Get, await GetApiBaseUriAsync("UserApi"), BindRoute("users/{id}", ("id", id)));
}
```

### Static web assets outside Development

Blazor's `_framework/blazor.web.js`, and the static assets of referenced packages, come from the build's static web
assets manifest. ASP.NET Core only loads it in `Development`, so an unpublished build run in `Local`, `Testing` or a test
host would answer an empty script and render blank interactive pages. `UseToolkitHostUi` calls
`UseToolkitUiStaticWebAssets()` first to load it in every environment; call it yourself before `MapStaticAssets()` if you
build the pipeline without `UseToolkitHostUi` (`MapToolkitUiBranch` calls it too). A host with no manifest of its own
(e.g. a test project hosting a UI package) can point at the package's with
`builder.WebHost.UseToolkitUiStaticWebAssetsManifest(builder.Environment.ApplicationName, "<Package.Assembly>")`. Published applications are unaffected: their assets are in `wwwroot`.

## Pages and layout

Pages belong to the application (routes are compile-time constants), composed from the toolkit components. Add `@using Anarchy.Toolkit.Runtime.Web.Ui.Template.Component.Session` (and `.Shared`, `.Json`, `.Layout`) to the application's `_Imports.razor`, and register the toolkit assembly with the router only if you add routable components of your own there.

```razor
@* App.razor *@
<head>
    <UiHeadAssets Stylesheets='["user-admin.css"]' />
</head>
<body>
    <Routes />
    <UiBodyScripts />
</body>

@* Routes.razor: <NotAuthorized><RedirectToLogin /></NotAuthorized> *@

@* Pages/Login.razor *@
@page "/ui/login"
@layout LoginLayout
<LoginForm Title="User Admin" LogoPath="logo.png" Subtitle="User management" />

@* Pages/Logout.razor *@
@page "/ui/logout"
<LogoutRedirect />

@* Layout/MainLayout.razor *@
<header class="navbar-shell">
    <nav class="navbar">... <SessionBadge /></nav>
    <NotificationHost />
</header>
<main class="main-content">@Body</main>
<JsonModalHost />
```

A paginated table pairs the toolkit's classes with `PaginationState` (call `Paginate` once per change and keep the result):

```razor
<div class="users-table table-with-footer">
    <div class="table-scroll">
        <table class="sticky-edges-table">...</table>
    </div>
    <TablePaginationFooter State="Presenter.Pagination" OnChanged="Presenter.Refresh" />
</div>
<Pagination State="Presenter.Pagination" OnChanged="Presenter.Refresh" />
```

In presenters, report failures with `notifications.Error(exception)`; a `DownstreamHttpRequestException` shows the downstream response body under "More details".
