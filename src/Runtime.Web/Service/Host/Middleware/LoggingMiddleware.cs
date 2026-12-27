using Anarchy.Toolkit.Core.Telemetry;
using Anarchy.Toolkit.Core.Telemetry.Extensions.System;
using Anarchy.Toolkit.Runtime.Web.Extensions.System.Collections.Generic;
using System.Diagnostics;
using System.Runtime;

namespace Anarchy.Toolkit.Runtime.Web.Service.Host.Middleware;

/// <summary>
/// Middleware that logs each completed request (method, route pattern and status code) and records its duration metric.
/// </summary>
/// <remarks>
/// <para>
/// The duration is tagged with the status code, controller, action, request method and, for controller actions,
/// whether it was the first request to the action (<c>cold_start</c>); see <see cref="MiddlewareTagsExtensions"/>.
/// The log carries the matched route pattern (<c>unmatched</c> without one), never the requested path, which may hold
/// identifiers or secrets.
/// </para>
/// <para>
/// When a downstream component throws, the duration is still recorded with <c>success=false</c> and the exception
/// propagates, but nothing is logged. The status code is then <c>500</c>, or the one already sent when the response
/// had started.
/// </para>
/// <para>
/// Cold requests also record <c>jit_time</c>, the JIT compilation time spent while they ran. The runtime only
/// measures it for the whole process, so it includes the compilation caused by concurrent requests.
/// </para>
/// <para>Registered by <c>UseToolkitHostRestApi</c> before <see cref="ExceptionMiddleware"/>.</para>
/// </remarks>
/// <param name="next">The next delegate in the pipeline.</param>
/// <param name="telemetry">Application telemetry used for logging and metrics.</param>
public class LoggingMiddleware(
    RequestDelegate next,
    AppTelemetry telemetry)
{
    private const string UnmatchedRoute = "unmatched";

    // Used by pipelines whose services were registered without AddToolkitRequestLogging
    private readonly ColdStartTracker _fallbackTracker = new();

    /// <summary>Invokes the rest of the pipeline, then logs the request and records its duration.</summary>
    /// <param name="context">The current HTTP context.</param>
    /// <returns>A task that completes when the request has been processed.</returns>
    public async Task InvokeAsync(HttpContext context)
    {
        var caller = this.CalledFrom();
        var tracker = context.RequestServices?.GetService<ColdStartTracker>() ?? _fallbackTracker;
        var coldStart = IsColdStart(tracker, context);
        var initialJitTime = JitInfo.GetCompilationTime();
        var timer = Stopwatch.StartNew();
        var completed = false;

        try
        {
            // Execute all next steps in the pipeline
            await next(context);
            completed = true;
        }
        finally
        {
            var elapsed = timer.Elapsed;
            var jitTime = JitInfo.GetCompilationTime() - initialJitTime;

            // The endpoint is only known now when the middleware was added before routing
            coldStart ??= IsColdStart(tracker, context);
            RecordMetrics(caller, context, completed, elapsed, coldStart, jitTime);
        }

        telemetry.Log(
            LogLevel.Information,
            caller,
            null,
            "Finished {Method} request for route {Route} with code {StatusCode}",
            context.Request.Method,
            (context.GetEndpoint() as RouteEndpoint)?.RoutePattern.RawText ?? UnmatchedRoute,
            context.Response.StatusCode);
    }

    private void RecordMetrics(CallSite caller, HttpContext context, bool completed, TimeSpan elapsed, bool? coldStart,
                               TimeSpan jitTime)
    {
        var tags = completed
            ? MiddlewareTagsExtensions.FromStatusCode(context.Response.StatusCode)
            : MiddlewareTagsExtensions.FromFailure(context.Response);

        telemetry.RecordDuration(caller, elapsed, tags
            .WithController(context)
            .WithAction(context)
            .WithRequestMethod(context.Request)
            .WithColdStart(coldStart));

        if (coldStart is true)
        {
            KeyValuePair<string, object?>[] jitTags = [];
            telemetry.RecordDuration(AppTelemetry.MetricName(caller, MetricSuffixes.JitTime), jitTime, jitTags
                .WithController(context)
                .WithAction(context));
        }
    }

    private static bool? IsColdStart(ColdStartTracker tracker, HttpContext context) =>
        MiddlewareTagsExtensions.FindControllerAction(context) is var (controller, action)
            ? tracker.IsFirstRequest(controller, action)
            : null;
}
