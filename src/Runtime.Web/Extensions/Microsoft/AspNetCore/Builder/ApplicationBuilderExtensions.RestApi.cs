using Anarchy.Toolkit.Runtime.Web.Service.Host.Middleware;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Options;

namespace Anarchy.Toolkit.Runtime.Web.Extensions.Microsoft.AspNetCore.Builder;

/// <summary>
/// <see cref="IApplicationBuilder"/> extensions that compose the toolkit HTTP request pipelines (shared middlewares,
/// static assets and the REST API / UI hosts).
/// </summary>
public static partial class ApplicationBuilderExtensions
{
    extension(IApplicationBuilder app)
    {
        /// <summary>
        /// Serves the application's own <c>wwwroot</c> files, then the assets embedded in this package, so an
        /// application file overrides the packaged one at the same path (e.g. <c>favicon.svg</c>).
        /// </summary>
        /// <param name="environment">The hosting environment; its <c>WebRootPath</c> is served when it exists.</param>
        /// <returns>The application builder, for chaining.</returns>
        public IApplicationBuilder UseToolkitRestApiStaticFiles(IHostEnvironment environment)
        {
            var embedded = new EmbeddedFileProvider(typeof(ApplicationBuilderExtensions).Assembly, SharedWebStaticAssetsRoot);
            var webRoot = (environment as IWebHostEnvironment)?.WebRootPath is { } root && Directory.Exists(root)
                ? new PhysicalFileProvider(root)
                : null;

            return app.UseStaticFiles(new StaticFileOptions
            {
                FileProvider = webRoot is null ? embedded : new CompositeFileProvider(webRoot, embedded)
            });
        }

        /// <summary>
        /// Adds <see cref="LoggingMiddleware"/> unless <see cref="RequestLoggingOptions.Enabled"/> is
        /// <see langword="false"/>.
        /// </summary>
        /// <returns>The application builder, for chaining.</returns>
        public IApplicationBuilder UseToolkitLogging()
        {
            var options = app.ApplicationServices.GetService<IOptions<RequestLoggingOptions>>()?.Value;

            return options is { Enabled: false } ? app : app.UseMiddleware<LoggingMiddleware>();
        }

        /// <summary>
        /// Adds <see cref="ExceptionMiddleware"/>. It must run after routing (so the endpoint and its
        /// <c>[IgnoreExceptionHandling]</c> attribute are known) and before the endpoints.
        /// </summary>
        /// <returns>The application builder, for chaining.</returns>
        public IApplicationBuilder UseToolkitExceptionHandling()
        {
            return app.UseMiddleware<ExceptionMiddleware>();
        }

        /// <summary>
        /// The REST middlewares: <c>UseToolkitCommonMiddlewares</c> (with <paramref name="onAfterRouting"/> right after
        /// routing), <see cref="UseToolkitLogging"/>, <see cref="UseToolkitExceptionHandling"/>,
        /// <see cref="UseToolkitRestPipelineSteps"/>, then <paramref name="onBeforeEndpoints"/>.
        /// </summary>
        /// <param name="environment">The hosting environment.</param>
        /// <param name="onAfterRouting">Runs right after <c>UseRouting</c> (CORS, rate limiting).</param>
        /// <param name="onBeforeEndpoints">
        /// Runs after authorization, logging and exception handling: its middleware is logged, its exceptions are
        /// mapped and the user is authenticated.
        /// </param>
        /// <returns>The application builder, for chaining.</returns>
        public IApplicationBuilder UseToolkitMiddlewaresRest(IHostEnvironment environment,
                                                             Action<IApplicationBuilder>? onAfterRouting = null,
                                                             Action<IApplicationBuilder>? onBeforeEndpoints = null)
        {
            app.UseToolkitCommonMiddlewares(environment, onAfterRouting)
                .UseToolkitLogging()
                .UseToolkitExceptionHandling(); // must be between UseRouting and UseEndpoints

            app.UseToolkitRestPipelineSteps();
            onBeforeEndpoints?.Invoke(app);

            return app;
        }

        /// <summary>
        /// Applies every <see cref="ToolkitRestPipelineStep"/> registered with <c>AddToolkitRestPipelineStep</c>, in
        /// registration order. <see cref="UseToolkitMiddlewaresRest"/> calls it just before <c>onBeforeEndpoints</c>.
        /// </summary>
        /// <returns>The application builder, for chaining.</returns>
        public IApplicationBuilder UseToolkitRestPipelineSteps()
        {
            foreach (var step in app.ApplicationServices.GetServices<ToolkitRestPipelineStep>())
            {
                step.Configure(app);
            }

            return app;
        }

        /// <summary>Maps the controllers.</summary>
        /// <returns>The application builder, for chaining.</returns>
        public IApplicationBuilder UseToolkitEndpointsRest()
        {
            return app.UseEndpoints(routeBuilder => routeBuilder.MapControllers());
        }

        /// <summary>
        /// Configures the toolkit REST API pipeline.
        /// Includes static files, middleware, and endpoints.
        /// </summary>
        /// <remarks>
        /// Order: <see cref="UseToolkitRestApiStaticFiles"/> (the application's <c>wwwroot</c>, then the assets
        /// embedded in this package), <c>UseToolkitHealthEndpoints</c> (anonymous, before HTTPS redirection and
        /// authentication), <see cref="UseToolkitMiddlewaresRest"/> (<c>UseToolkitCommonMiddlewares</c>,
        /// <see cref="UseToolkitLogging"/>, <see cref="UseToolkitExceptionHandling"/>) and finally
        /// <see cref="UseToolkitEndpointsRest"/>. Swagger is not part of it: <c>AddToolkitSwagger</c> from
        /// <c>Anarchy.Toolkit.Runtime.Web.Swagger</c> puts the Swagger UI and the <c>GET /</c> redirect in front of it.
        /// Called by <see cref="Anarchy.Toolkit.Runtime.Web.Composition.Startup.RestApiWebAppStartupBase{TAppSettingsDiModule, TAppSettings}.Configure"/>.
        /// Each step is public, so a startup can compose its own pipeline from them.
        /// </remarks>
        /// <param name="environment">The hosting environment.</param>
        /// <param name="onAfterRouting">Runs right after <c>UseRouting</c> (CORS, rate limiting).</param>
        /// <param name="onBeforeEndpoints">Runs just before the endpoints, after authorization, logging and exception handling.</param>
        /// <returns>The application builder, for chaining.</returns>
        public IApplicationBuilder UseToolkitHostRestApi(IHostEnvironment environment,
                                                         Action<IApplicationBuilder>? onAfterRouting = null,
                                                         Action<IApplicationBuilder>? onBeforeEndpoints = null)
        {
            return app
                    .UseToolkitRestApiStaticFiles(environment)
                    .UseToolkitHealthEndpoints()
                    .UseToolkitMiddlewaresRest(environment, onAfterRouting, onBeforeEndpoints)
                    .UseToolkitEndpointsRest()
                ;
        }
    }
}
