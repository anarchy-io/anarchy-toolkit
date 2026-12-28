using Anarchy.Toolkit.Core.Telemetry;
using Anarchy.Toolkit.Core.Telemetry.Extensions.System;
using Anarchy.Toolkit.Runtime.Web.Presentation.Attribute;
using Anarchy.Toolkit.Runtime.Web.Service.Host.ExceptionHandling;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.Extensions.Options;

namespace Anarchy.Toolkit.Runtime.Web.Service.Host.Middleware;

/// <summary>
///     Middleware responsible for handling Exceptions being thrown and converting them to the correct StatusCode.
///     Also, while handling any exceptions the ErrorStack, ErrorMessage and BaseError are being extracted and written
///     to the Response Body.
/// </summary>
/// <remarks>
/// <para>
/// The error is logged, then the <see cref="IExceptionResponseMapper"/> resolved from the request services decides
/// the status code and body (<see cref="DefaultExceptionResponseMapper"/> when none is registered: <c>400</c> for
/// <see cref="InvalidOperationException"/> and Newtonsoft <c>JsonException</c>, <c>500</c> otherwise, with the
/// details redacted outside local environments, see <see cref="ExceptionHandlingOptions"/>).
/// </para>
/// <para>
/// Actions decorated with <see cref="Anarchy.Toolkit.Runtime.Web.Presentation.Attribute.IgnoreExceptionHandlingAttribute"/>
/// bypass this handling. If the response has started or the request has been aborted, the failure propagates without
/// writing a replacement response. The middleware must run after routing so the endpoint is known.
/// </para>
/// </remarks>
/// <param name="next">The next delegate in the pipeline.</param>
/// <param name="telemetry">Application telemetry used to log errors.</param>
public class ExceptionMiddleware(
    RequestDelegate next,
    AppTelemetry telemetry)
{
    /// <summary>Invokes the rest of the pipeline, converting unhandled exceptions into an error response.</summary>
    /// <param name="context">The current HTTP context.</param>
    /// <returns>A task that completes when the request has been processed.</returns>
    public async Task InvokeAsync(HttpContext context)
    {
        if (IsIgnoreExceptionHandlingAttributeApplied(context))
        {
            await next(context);
            return;
        }

        try
        {
            await next(context);
        }
        catch (Exception exception)
        {
            var caller = this.CalledFrom();
            telemetry.Log(LogLevel.Error, caller, exception, "Request failed with an unhandled exception in middleware");

            if (context.Response.HasStarted || context.RequestAborted.IsCancellationRequested)
            {
                throw;
            }

            await WriteExceptionResponseAsync(exception, context);
        }
    }

    private static async Task WriteExceptionResponseAsync(Exception exception, HttpContext httpContext)
    {
        var response = ResolveMapper(httpContext).Map(httpContext, exception);
        httpContext.Response.StatusCode = response.StatusCode;
        await httpContext.Response.WriteAsJsonAsync(response.Body, response.Body.GetType(), options: null,
            contentType: response.ContentType, httpContext.RequestAborted);
    }

    private static IExceptionResponseMapper ResolveMapper(HttpContext httpContext)
    {
        var services = httpContext.RequestServices;
        if (services?.GetService<IExceptionResponseMapper>() is { } mapper)
        {
            return mapper;
        }

        return new DefaultExceptionResponseMapper(
            services?.GetService<IOptions<ExceptionHandlingOptions>>()?.Value ?? new ExceptionHandlingOptions(),
            services?.GetService<IHostEnvironment>());
    }

    private static bool IsIgnoreExceptionHandlingAttributeApplied(HttpContext context)
    {
        var methodInfo = context.GetEndpoint()?.Metadata.GetMetadata<ControllerActionDescriptor>()?.MethodInfo;
        var ignoreExceptionHandlingAttributes =
            methodInfo?.GetCustomAttributes(typeof(IgnoreExceptionHandlingAttribute), true);

        return ignoreExceptionHandlingAttributes != null && ignoreExceptionHandlingAttributes.Length != 0;
    }
}
