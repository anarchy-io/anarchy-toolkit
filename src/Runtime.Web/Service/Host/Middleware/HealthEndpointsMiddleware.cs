using Anarchy.Toolkit.Bootstrap.Extensions.Microsoft.Extensions.Hosting;
using Anarchy.Toolkit.Core.Health.Endpoints;
using Anarchy.Toolkit.Core.Health.Extensions.Microsoft.Extensions.DependencyInjection;
using Anarchy.Toolkit.Core.Health.Service.Health;
using Anarchy.Toolkit.Core.Health.Status;
using Anarchy.Toolkit.Core.Telemetry;
using Anarchy.Toolkit.Core.Telemetry.Extensions.System;
using Microsoft.Extensions.Options;
using System.Diagnostics;
using System.Net.Mime;
using System.Reflection;

namespace Anarchy.Toolkit.Runtime.Web.Service.Host.Middleware;

/// <summary>
/// Middleware serving the toolkit health endpoints (<see cref="HealthEndpointOptions.InstancePath"/>,
/// <see cref="HealthEndpointOptions.ServicesPath"/> and <see cref="HealthEndpointOptions.StatusPath"/>) on every web
/// host: plain web, container and Lambda.
/// </summary>
/// <remarks>
/// <para>Added by <c>UseToolkitHealthEndpoints()</c>. A matching <c>GET</c> is answered here and never reaches
/// routing, authentication or MVC, so the endpoints are anonymous; other methods get <c>405</c> and other paths go
/// to the next middleware.</para>
/// <para>Everything is resolved from the request's scope: the scoped <c>IHealthCheck</c>s (see
/// <c>GetHealthChecks</c>), the <see cref="IHealthResponseWriter"/> (default <see cref="DefaultHealthResponseWriter"/>),
/// <see cref="HealthEndpointOptions"/> and <see cref="ApplicationInformation"/> (default: the entry assembly's
/// <see cref="AssemblyBuildMetadata"/>). <see cref="HealthEndpointOptions.ExposeDetails"/> defaults to
/// <c>IsLocal()</c>. The services check records its duration through <see cref="AppTelemetry"/> when registered.</para>
/// </remarks>
/// <param name="next">The next delegate in the pipeline.</param>
public class HealthEndpointsMiddleware(RequestDelegate next)
{
    private static readonly Lazy<ApplicationInformation> FallbackInformation = new(() =>
        new ApplicationInformation(new AssemblyBuildMetadata(Assembly.GetEntryAssembly() ?? typeof(HealthEndpointsMiddleware).Assembly)));

    /// <summary>Serves a health endpoint, or calls the next middleware.</summary>
    /// <param name="context">The current HTTP context.</param>
    /// <returns>A task that completes when the request has been processed.</returns>
    public async Task InvokeAsync(HttpContext context)
    {
        var services = context.RequestServices;
        var options = services.GetService<IOptions<HealthEndpointOptions>>()?.Value ?? new HealthEndpointOptions();
        var endpoint = HealthEndpointDispatcher.Match(options, context.Request.Path.Value);

        if (endpoint is null)
        {
            await next(context);
            return;
        }

        if (!HttpMethods.IsGet(context.Request.Method) && !HttpMethods.IsHead(context.Request.Method))
        {
            context.Response.StatusCode = StatusCodes.Status405MethodNotAllowed;
            context.Response.ContentType = MediaTypeNames.Text.Plain;
            await context.Response.WriteAsync("Only GET requests are allowed.", context.RequestAborted);
            return;
        }

        var writer = services.GetService<IHealthResponseWriter>() ?? new DefaultHealthResponseWriter();
        var exposeDetails = options.ExposeDetails
                            ?? services.GetService<IHostEnvironment>()?.IsLocal()
                            ?? false;
        var telemetry = services.GetService<AppTelemetry>();
        var caller = this.CalledFrom();
        var timer = Stopwatch.StartNew();

        var response = await HealthEndpointDispatcher.RespondAsync(
            endpoint.Value,
            writer,
            new HealthResponseContext(exposeDetails, options),
            () => services.GetHealthChecks(),
            () => services.GetService<ApplicationInformation>()
                  ?? (services.GetService<IBuildMetadata>() is { } metadata
                      ? new ApplicationInformation(metadata)
                      : FallbackInformation.Value),
            context.RequestAborted);

        if (endpoint == HealthEndpoint.Services)
        {
            telemetry?.RecordDuration(caller, timer.Elapsed,
                new KeyValuePair<string, object?>("success", response.StatusCode < 400));
        }

        context.Response.StatusCode = response.StatusCode;
        context.Response.ContentType = response.ContentType;
        context.Response.ContentLength = response.Body.Length;
        if (!HttpMethods.IsHead(context.Request.Method))
        {
            await context.Response.Body.WriteAsync(response.Body, context.RequestAborted);
        }
    }
}
