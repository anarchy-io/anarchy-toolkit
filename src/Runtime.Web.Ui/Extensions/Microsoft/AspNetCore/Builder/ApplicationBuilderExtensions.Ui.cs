using Anarchy.Toolkit.Runtime.Web.Extensions.Microsoft.AspNetCore.Builder;
using Anarchy.Toolkit.Runtime.Web.Ui.Entity.Ui;
using Anarchy.Toolkit.Runtime.Web.Ui.Extensions.Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Hosting.StaticWebAssets;
using Microsoft.Extensions.FileProviders;
using System.Runtime.CompilerServices;

namespace Anarchy.Toolkit.Runtime.Web.Ui.Extensions.Microsoft.AspNetCore.Builder;

/// <summary>
/// Extension methods for configuring ASP.NET Core application builder for UI applications.
/// </summary>
public static class ApplicationBuilderExtensions
{
    private const string UiStaticAssetsRoot = "Anarchy.Toolkit.Runtime.Web.Ui.wwwroot";

    // Keeps a branch's endpoints out of the application's global route table.
    private const string GlobalEndpointRouteBuilderKey = "__GlobalEndpointRouteBuilder";

    private static readonly ConditionalWeakTable<IWebHostEnvironment, object> StaticWebAssetsLoaded = [];

    /// <param name="app">The application builder.</param>
    extension(IApplicationBuilder app)
    {
        /// <summary>
        /// Serves the UI assets embedded in this package (<c>css/toolkit-ui.css</c>, <c>js/toolkit-ui.js</c>).
        /// </summary>
        /// <returns>The application builder, for chaining.</returns>
        public IApplicationBuilder UseToolkitUiStaticFiles()
        {
            return app.UseStaticFiles(new StaticFileOptions
            {
                FileProvider = new EmbeddedFileProvider(
                    typeof(ApplicationBuilderExtensions).Assembly,
                    UiStaticAssetsRoot
                )
            });
        }

        /// <summary>
        /// Makes static web assets (e.g. Blazor's <c>_framework/blazor.web.js</c> and assets of referenced packages)
        /// available to <c>MapStaticAssets</c> when an unpublished build runs outside <c>Development</c>, e.g. in a
        /// <c>Local</c> or <c>Testing</c> environment or a test host, where ASP.NET Core leaves them out and interactive
        /// pages stay blank.
        /// </summary>
        /// <remarks>
        /// Does nothing for published applications (they have no runtime manifest; the assets are in <c>wwwroot</c>) and
        /// when already applied. In <c>Development</c>, where ASP.NET Core usually loads them already, it also covers
        /// hosts whose manifest is only known from the <c>staticWebAssets</c> setting. Call it before
        /// <c>MapStaticAssets</c>; <c>UseToolkitUi</c> and <c>UseToolkitHostUi</c> call it for you.
        /// </remarks>
        /// <returns>The application builder, for chaining.</returns>
        public IApplicationBuilder UseToolkitUiStaticWebAssets()
        {
            var environment = app.ApplicationServices.GetService<IWebHostEnvironment>();
            if (environment is null)
            {
                return app;
            }

            var configuration = app.ApplicationServices.GetRequiredService<IConfiguration>();
            var manifest = configuration[WebHostDefaults.StaticWebAssetsKey]
                ?? Path.Combine(AppContext.BaseDirectory, $"{environment.ApplicationName}.staticwebassets.runtime.json");
            if (!File.Exists(manifest))
            {
                return app;
            }

            lock (StaticWebAssetsLoaded)
            {
                if (StaticWebAssetsLoaded.TryGetValue(environment, out _))
                {
                    return app;
                }

                StaticWebAssetsLoader.UseStaticWebAssets(environment, configuration);
                StaticWebAssetsLoaded.Add(environment, new object());
            }
            return app;
        }

        /// <summary>
        /// Adds the minimal toolkit UI pipeline: <c>UseToolkitUiStaticWebAssets</c>, the shared toolkit static files, <c>UseToolkitUiStaticFiles</c> and
        /// antiforgery. Needs no session or observability services; use it on a plain <c>WebApplication</c>
        /// registered with <c>AddToolkitUi</c>.
        /// </summary>
        /// <remarks>
        /// Antiforgery must run after routing and authentication: when you add those yourself, call them before this.
        /// Works inside an <c>app.Map("/sub/path", ...)</c> branch; set <see cref="Anarchy.Toolkit.Runtime.Web.Ui.Entity.Ui.UiRoutingOptions.PathBase"/>
        /// to the same path so rendered links resolve under it.
        /// </remarks>
        /// <returns>The application builder, for chaining.</returns>
        public IApplicationBuilder UseToolkitUi()
        {
            return AntiforgeryApplicationBuilderExtensions.UseAntiforgery(app
                    .UseToolkitUiStaticWebAssets()
                    .UseToolkitStaticFiles()
                    .UseToolkitUiStaticFiles())
                ;
        }

        /// <summary>
        /// Configures the toolkit UI pipeline for a Blazor Web application.
        /// Includes static files, routing, authentication and antiforgery, but NOT endpoints.
        /// Call UseEndpoints afterwards to map the UI's endpoints.
        /// </summary>
        /// <remarks>
        /// Order: <c>UseToolkitUiStaticWebAssets</c>, the shared toolkit static files, <c>UseToolkitUiStaticFiles</c>, the common toolkit middlewares
        /// (trace/correlation id, HTTPS redirection, compression, routing, authentication, authorization) and
        /// antiforgery.
        /// </remarks>
        /// <param name="environment">The hosting environment.</param>
        /// <returns>The application builder, for chaining.</returns>
        public IApplicationBuilder UseToolkitHostUi(IHostEnvironment environment)
        {
            return AntiforgeryApplicationBuilderExtensions.UseAntiforgery(app
                    .UseToolkitUiStaticWebAssets()
                    .UseToolkitStaticFiles()
                    .UseToolkitUiStaticFiles()
                    .UseToolkitCommonMiddlewares(environment))
                ;
        }

        /// <summary>
        /// Serves the interactive-server Blazor application <typeparamref name="TApp"/> under <paramref name="path"/>
        /// of a host: redirects the bare path to its trailing slash, runs the toolkit UI static files, routing and
        /// antiforgery in an isolated branch, maps the static assets and the Razor components.
        /// </summary>
        /// <remarks>
        /// Register the UI with <c>AddToolkitUi</c> and set <see cref="UiRoutingOptions.PathBase"/> to the same
        /// path. Each step can be turned off through <see cref="UiBranchOptions"/>.
        /// </remarks>
        /// <typeparam name="TApp">The root component.</typeparam>
        /// <param name="path">The path the UI is served under, e.g. <c>/admin</c>.</param>
        /// <param name="configure">Adjusts the <see cref="UiBranchOptions"/>.</param>
        /// <returns>The application builder, for chaining.</returns>
        public IApplicationBuilder MapToolkitUiBranch<TApp>(string path, Action<UiBranchOptions>? configure = null)
            where TApp : IComponent
        {
            ArgumentNullException.ThrowIfNull(path);
            var options = new UiBranchOptions();
            configure?.Invoke(options);
            path = "/" + path.Trim('/');

            if (options.RedirectToTrailingSlash)
            {
                app.Use((http, next) => {
                    if (!http.Request.Path.Equals(path, StringComparison.OrdinalIgnoreCase))
                    {
                        return next(http);
                    }

                    http.Response.Redirect(path + "/");
                    return Task.CompletedTask;
                });
            }

            return app.Map(path, ui => {
                // A branch created by Map starts with fresh properties, so the global endpoint route builder must be
                // passed down explicitly for the branch's endpoints to join the application's route table.
                if (options.IsolateRoutes)
                {
                    ui.Properties.Remove(GlobalEndpointRouteBuilderKey);
                }
                else if (app.Properties.TryGetValue(GlobalEndpointRouteBuilderKey, out var globalEndpoints))
                {
                    ui.Properties[GlobalEndpointRouteBuilderKey] = globalEndpoints;
                }

                ui.UseToolkitUiStaticWebAssets()
                    .UseToolkitStaticFiles()
                    .UseToolkitUiStaticFiles()
                    .UseRouting();
                AntiforgeryApplicationBuilderExtensions.UseAntiforgery(ui)
                    .UseEndpoints(endpoints => {
                        if (options.MapStaticAssets)
                        {
                            endpoints.MapToolkitUiStaticAssets([.. options.FallbackStaticWebAssets]);
                        }

                        options.ConfigureEndpoints?.Invoke(endpoints);
                        endpoints.MapToolkitUiComponents<TApp>();
                    });
            });
        }
    }

    /// <param name="builder">The web host builder.</param>
    extension(IWebHostBuilder builder)
    {
        /// <summary>
        /// Points the static web assets setting at the first runtime manifest found
        /// (<c>&lt;name&gt;.staticwebassets.runtime.json</c> next to the application), trying
        /// <paramref name="applicationName"/> and then <paramref name="fallbackApplicationNames"/>. Lets a host without a
        /// manifest of its own (e.g. a test project) serve the assets of a UI package. Does nothing when none exists.
        /// </summary>
        /// <param name="applicationName">The host's application name, tried first.</param>
        /// <param name="fallbackApplicationNames">Further manifest names to try, in order.</param>
        /// <returns>The web host builder, for chaining.</returns>
        public IWebHostBuilder UseToolkitUiStaticWebAssetsManifest(string applicationName, params string[] fallbackApplicationNames)
        {
            var manifest = new[] { applicationName }
                .Concat(fallbackApplicationNames)
                .Select(name => Path.Combine(AppContext.BaseDirectory, $"{name}.staticwebassets.runtime.json"))
                .FirstOrDefault(File.Exists);
            if (manifest is not null)
            {
                builder.UseSetting(WebHostDefaults.StaticWebAssetsKey, manifest);
            }

            return builder;
        }
    }
}
