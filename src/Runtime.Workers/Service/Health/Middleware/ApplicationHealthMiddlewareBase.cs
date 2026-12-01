using Anarchy.Toolkit.Core.Health.Endpoints;
using Microsoft.AspNetCore.Http;
using System.Net.Mime;

namespace Anarchy.Toolkit.Runtime.Workers.Service.Health.Middleware;

/// <summary>
/// ASP.NET Core middleware that handles GET requests to the health endpoints configured by
/// <see cref="HealthEndpointOptions"/> (by default /health/instance, /health/services, and /health/status).
/// </summary>
/// <remarks>
/// The bodies and status codes come from the <see cref="ApplicationHealthApi.Writer"/>; with the default
/// <see cref="DefaultHealthResponseWriter"/>:
/// <list type="bullet">
/// <item><c>GET /health/instance</c>: liveness; responds <c>200</c> with <c>{"status":"healthy"}</c>.</item>
/// <item><c>GET /health/services</c>: runs the service health reports; <c>200</c> when all pass, <c>500</c>
/// otherwise, with the JSON report (exception text only when <see cref="ApplicationHealthApi.ExposeDetails"/>).</item>
/// <item><c>GET /health/status</c>: application and build information as JSON.</item>
/// </list>
/// Non-GET requests to these paths get <c>405</c>; any other path is passed to the next middleware. The endpoints
/// are anonymous.
/// </remarks>
public abstract class ApplicationHealthMiddlewareBase
{
    /// <summary>
    /// Create a new instance of <see cref="ApplicationHealthMiddlewareBase"/>.
    /// </summary>
    /// <param name="next">The next middleware in the pipeline.</param>
    public ApplicationHealthMiddlewareBase(RequestDelegate next)
    {
        _next = next;
    }

    /// <summary>
    /// Handle a HTTP request, serving the health endpoints with <paramref name="healthApi"/> or passing the request
    /// on to the next middleware.
    /// </summary>
    /// <param name="context">The HTTP context.</param>
    /// <param name="healthApi">The health API producing the responses.</param>
    /// <returns>A task that completes when the request has been handled.</returns>
    protected async Task InvokeWithHealthApi(HttpContext context, ApplicationHealthApi healthApi)
    {
        var endpoint = HealthEndpointDispatcher.Match(healthApi.Options, context.Request.Path.Value);

        if (endpoint is null)
        {
            await _next(context);
        }
        else if (!HttpMethods.IsGet(context.Request.Method))
        {
            await WriteMethodNotAllowedAsync(context);
        }
        else
        {
            var response = await healthApi.RespondAsync(endpoint.Value, context.RequestAborted);

            context.Response.StatusCode = response.StatusCode;
            context.Response.ContentType = response.ContentType;
            await context.Response.Body.WriteAsync(response.Body, context.RequestAborted);
        }
    }

    private static Task WriteMethodNotAllowedAsync(HttpContext context)
    {
        context.Response.StatusCode = StatusCodes.Status405MethodNotAllowed;
        context.Response.ContentType = MediaTypeNames.Text.Plain;
        return context.Response.WriteAsync("Only GET requests are allowed.", context.RequestAborted);
    }

    private readonly RequestDelegate _next;
}
