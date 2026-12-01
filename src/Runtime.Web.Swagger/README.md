# Anarchy.Toolkit.Runtime.Web.Swagger

> Part of [Anarchy I/O Toolkit](https://anarchy-io.github.io/anarchy-toolkit/overview/), a .NET developer platform · **Pillar:** [Infrastructure](https://anarchy-io.github.io/anarchy-toolkit/overview/#the-three-pillars) · **Layer:** Runtime · [Package catalog](https://anarchy-io.github.io/anarchy-toolkit/packages/)

Swagger/OpenAPI for toolkit REST APIs: the OpenAPI document and the themed Swagger UI.

```bash
dotnet add package Anarchy.Toolkit.Runtime.Web.Swagger
```

- `AddToolkitSwagger(apiName, appSettings, environment, ...)` registers the OpenAPI 3.2 document at `swagger/spec/swagger.json` and serves Swagger UI at `/swagger`, with `GET /` redirecting to it.
- The document declares an `oauth2` client-credentials scheme when the settings implement `IAuthServiceAppSettings`, documents `[Authorize]` policies (`AuthorizeCheckOperationFilter`) and the `Accept-Encoding` header (`AcceptEncodingHeaderOperationFilter`), describes the runtime (`SwaggerDescriptionBuilder`, `SwaggerDescriptionOptions`) and adds a server from `BASE_PATH`.
- Hosts composing their own pipeline call `AddToolkitSwaggerGen(...)` (or `AddToolkitSwagger(..., addToPipeline: false)`) and place `app.UseToolkitSwagger(...)` themselves; its blocks are `UseToolkitSwaggerStaticFiles`, `UseToolkitSwaggerRootRedirect`, `UseSwagger` and `UseToolkitSwaggerUI`. The startup filter of `AddToolkitSwagger` is registered once, and `UseToolkitSwagger` never adds Swagger twice to a pipeline.

## When to use it

Use it for REST APIs that publish an OpenAPI document or a Swagger UI. APIs without them only need `Anarchy.Toolkit.Runtime.Web`, which references neither Swashbuckle nor Microsoft.OpenApi. `anarchy-toolkit scaffold api` adds it unless `--no-swagger` is given.

## How to use it

```csharp
public sealed class Startup(IWebHostEnvironment environment, IConfiguration configuration)
    : RestApiWebAppStartupBase<ModuleAppSettings, AppSettings>(environment, configuration)
{
    protected override string ApiName => "Orders API";

    protected override IServiceCollection ConfigureWebCustomServices(IServiceCollection services) =>
        base.ConfigureWebCustomServices(services)
            .AddToolkitSwagger(ApiName, AppSettings, Environment, titlePrefix: "[Orders]");
}
```

`oauthScopes` lists the scopes offered by the Swagger UI client-credentials flow, `titlePrefix` (default `[API]`) prefixes the document and page titles, and `descriptionOptions` adds repository, dashboard, documentation and team links to the description.

### Document, OAuth and UI availability

Configure `ToolkitSwaggerOptions` through DI before or after calling `AddToolkitSwagger` (or `AddToolkitSwaggerGen`):

```csharp
services.Configure<ToolkitSwaggerOptions>(options => {
    options.DocumentName = "public"; // a single URL path segment
    options.DocumentVersion = "2.0";
    options.LicenseName = "Example license";
    options.OAuthTokenUrl = new Uri("https://identity.example.test/token");
    options.UiEnvironments = ["Development", "Testing"];
});
```

The defaults remain document name `spec`, version `1.0.1`, license `UNLICENSED`, and UI in every environment. The document name also selects the UI endpoint. UI environment names are case-insensitive; an empty list disables the UI everywhere. The OpenAPI document remains available even when the UI is disabled, so restrict document access separately if needed.

By default, auth settings enable a client-credentials flow with the token URL derived from `AuthService.Host` and scopes from `oauthScopes`. `OAuthTokenUrl` overrides that URL and enables the flow even without auth settings. To use a different flow or scope descriptions, supply `OAuthFlows` as an `OpenApiOAuthFlows` containing the desired URLs and scopes; it replaces the default flow, including `OAuthTokenUrl` and `oauthScopes`. Never put client secrets in the document or UI configuration.

### Swagger UI theme

Swagger UI is themed by default, with the Anarchy palette, header logo (white text, since the header bar stays dark in both modes) and favicon, in light and dark mode. The page follows the system light/dark preference by default, and a three-state control in the header (auto, light, dark) sets an explicit choice that is remembered in the browser. The theme is a mechanism rather than a brand: the stylesheet reads every colour, font and radius from a separate colours stylesheet, so you can rebrand by changing only the colours.

- **Change the colours.** Copy [`wwwroot/css/swagger-colors.css`](https://github.com/anarchy-io/anarchy-toolkit/blob/main/src/Runtime.Web.Swagger/wwwroot/css/swagger-colors.css) to your API project's `wwwroot/css/swagger-colors.css` and edit the values. Each colour is a `light-dark(<light>, <dark>)` pair, except the header bar, which stays dark in both modes so the logo (white text, `images/logo-dark.png`) keeps its contrast; set `DarkLogo` only if your colours make the header change with the mode. The packaged assets follow the usual `wwwroot` layout (`css/swagger-colors.css`, `css/swagger-theme.css` and `js/swagger-theme.js` in this package; `images/logo.png`, `images/logo-dark.png`, and `favicon.svg` and `favicon.png` at the root in `Anarchy.Toolkit.Runtime.Web`), and files in your API project's `wwwroot` are served first, so a `wwwroot/favicon.svg` or `wwwroot/images/logo.png` replaces the packaged one the same way.
- **Point elsewhere.** `services.Configure<SwaggerThemeOptions>(...)` sets `ColorsStylesheet`, `Stylesheet`, `Script`, `Logo`, `DarkLogo`, `Favicon` and `FallbackFavicon` (relative to the application base path, or absolute). Set `Stylesheet` to your own file to replace the theme entirely.
- **Turn it off.** `services.Configure<SwaggerThemeOptions>(theme => theme.Enabled = false)` keeps Swagger UI's own look and favicon.

The theme uses system fonts only and changes colours, type and borders, not layouts. Swagger UI's class names are not a stable API, so check the theme after upgrading Swashbuckle.

The OpenAPI document is served as OpenAPI 3.2 by default; set `SwaggerOptions.OpenApiVersion` with `services.Configure<SwaggerOptions>(...)` to serve another version.

See the [package catalog](https://anarchy-io.github.io/anarchy-toolkit/packages/) and [toolkit overview](https://anarchy-io.github.io/anarchy-toolkit/overview/).

## Third-party dependencies

This package brings these libraries, which its name does not announce:

| Library | Why | In the public API? |
|---|---|---|
| [Swashbuckle.AspNetCore](https://www.nuget.org/packages/Swashbuckle.AspNetCore) | Generates the OpenAPI document and serves Swagger UI | Yes: the operation filters implement its `IOperationFilter`; `SwaggerOptions` sets the OpenAPI version |
| [Microsoft.OpenApi](https://www.nuget.org/packages/Microsoft.OpenApi) | The OpenAPI document model | Yes: the filters take `OpenApiOperation` |

## Releases

See the [release notes](RELEASE-NOTES.md) for the complete release history.
