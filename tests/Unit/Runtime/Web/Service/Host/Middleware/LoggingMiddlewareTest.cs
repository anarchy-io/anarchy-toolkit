using Anarchy.Toolkit.Runtime.Web.Service.Host.Middleware;
using Anarchy.Toolkit.Testing.Telemetry;
using AwesomeAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Patterns;

namespace Anarchy.Toolkit.Tests.Unit.Runtime.Web.Service.Host.Middleware;

public sealed class LoggingMiddlewareTest : IDisposable
{
    private const string DurationMetric = "logging_middleware.invoke_async.execution_time";
    private const string JitTimeMetric = "logging_middleware.invoke_async.jit_time";

    private readonly TestTelemetry _telemetry = new();

    public void Dispose() => _telemetry.Dispose();

    [Fact]
    public async Task InvokeAsync_EmitsRequestLogsAndMetricsThroughTheInjectedTelemetry()
    {
        var context = new DefaultHttpContext();
        context.Request.Method = HttpMethods.Post;
        context.Request.Path = "/orders";
        var middleware = new LoggingMiddleware(httpContext => {
            httpContext.Response.StatusCode = StatusCodes.Status201Created;
            return Task.CompletedTask;
        }, _telemetry.Telemetry);

        await middleware.InvokeAsync(context);

        _telemetry.Logs.Should().Contain(log => log.MessageTemplate!.Contains("Finished {Method} request"));
        _telemetry.Metrics.Metrics.Should().ContainSingle(metric => metric.Kind == MetricKind.Duration
                                                                  && metric.Name == DurationMetric)
            .Which.Should().Match<RecordedMetric>(metric => metric.HasTag("request_method", "POST")
                                                            && metric.HasTag("status_code", "201")
                                                            && metric.HasTag("success", true));
    }

    [Fact]
    public async Task InvokeAsync_WhenDownstreamThrows_RecordsA500AndPropagatesTheException()
    {
        var failure = new InvalidOperationException("downstream failed");
        var middleware = new LoggingMiddleware(_ => throw failure, _telemetry.Telemetry);

        var act = () => middleware.InvokeAsync(ActionContext());

        (await act.Should().ThrowAsync<InvalidOperationException>()).Which.Should().BeSameAs(failure);
        var duration = _telemetry.Metrics.Named(DurationMetric).Should().ContainSingle().Subject;
        duration.HasTag("status_code", "500").Should().BeTrue();
        duration.HasTag("success", false).Should().BeTrue();
        duration.HasTag("controller", "Orders").Should().BeTrue();
        _telemetry.Logs.Should().BeEmpty();
    }

    [Fact]
    public async Task InvokeAsync_WhenDownstreamThrowsAfterTheResponseStarted_RecordsTheSentStatusAsAFailure()
    {
        var context = ActionContext();
        context.Features.Set<IHttpResponseFeature>(new StartedResponseFeature { StatusCode = StatusCodes.Status200OK });
        var middleware = new LoggingMiddleware(_ => throw new InvalidOperationException("stream failed"),
            _telemetry.Telemetry);

        var act = () => middleware.InvokeAsync(context);

        await act.Should().ThrowAsync<InvalidOperationException>();
        var duration = _telemetry.Metrics.Named(DurationMetric).Should().ContainSingle().Subject;
        duration.HasTag("status_code", "200").Should().BeTrue();
        duration.HasTag("success", false).Should().BeTrue();
    }

    [Theory]
    [InlineData("GET", "GET")]
    [InlineData("patch", "PATCH")]
    [InlineData("PROPFIND", "OTHER")]
    [InlineData("X-RANDOM-1", "OTHER")]
    public async Task InvokeAsync_BoundsTheRequestMethodTag(string method, string expected)
    {
        var context = ActionContext();
        context.Request.Method = method;

        await SuccessfulMiddleware().InvokeAsync(context);

        _telemetry.Metrics.Named(DurationMetric).Should().ContainSingle()
            .Which.HasTag("request_method", expected).Should().BeTrue();
    }

    [Fact]
    public async Task InvokeAsync_FlagsOnlyTheFirstRequestToAnActionAsColdAndRecordsItsJitTime()
    {
        var middleware = SuccessfulMiddleware();

        await middleware.InvokeAsync(ActionContext());
        await middleware.InvokeAsync(ActionContext());

        _telemetry.Metrics.Named(DurationMetric).Select(metric => metric.Tags["cold_start"])
            .Should().Equal(true, false);
        var jitTime = _telemetry.Metrics.Named(JitTimeMetric).Should().ContainSingle().Subject;
        jitTime.Kind.Should().Be(MetricKind.Duration);
        jitTime.Value.Should().BeGreaterThanOrEqualTo(0);
        jitTime.HasTag("controller", "Orders").Should().BeTrue();
        jitTime.HasTag("controller_action", "Get").Should().BeTrue();
    }

    [Fact]
    public async Task InvokeAsync_WhenRoutingRunsDownstream_StillFlagsTheColdRequest()
    {
        var routed = ActionContext().GetEndpoint();
        var middleware = new LoggingMiddleware(httpContext => {
            httpContext.SetEndpoint(routed);
            return Task.CompletedTask;
        }, _telemetry.Telemetry);

        await middleware.InvokeAsync(new DefaultHttpContext());

        _telemetry.Metrics.Named(DurationMetric).Should().ContainSingle()
            .Which.HasTag("cold_start", true).Should().BeTrue();
    }

    [Fact]
    public async Task InvokeAsync_WithARouteEndpoint_LogsItsPatternInsteadOfThePath()
    {
        var context = ActionContext();
        context.Request.Path = "/orders/secret-id";

        await SuccessfulMiddleware().InvokeAsync(context);

        var log = _telemetry.Logs.Should().ContainSingle().Subject;
        log.Property("Route").Should().Be("orders/{id}");
        log.Message.Should().Contain("for route orders/{id} with code 200").And.NotContain("secret-id");
    }

    [Fact]
    public async Task InvokeAsync_WithoutARouteEndpoint_LogsUnmatchedAndOmitsTheColdStartTag()
    {
        var context = new DefaultHttpContext();
        context.Request.Path = "/orders/secret-id";

        await SuccessfulMiddleware().InvokeAsync(context);

        var log = _telemetry.Logs.Should().ContainSingle().Subject;
        log.Property("Route").Should().Be("unmatched");
        log.Message.Should().NotContain("secret-id");
        _telemetry.Metrics.Named(DurationMetric).Should().ContainSingle()
            .Which.Tags.ContainsKey("cold_start").Should().BeFalse();
        _telemetry.Metrics.Named(JitTimeMetric).Should().BeEmpty();
    }

    private LoggingMiddleware SuccessfulMiddleware() => new(_ => Task.CompletedTask, _telemetry.Telemetry);

    private static DefaultHttpContext ActionContext()
    {
        var context = new DefaultHttpContext();
        context.Request.Method = HttpMethods.Get;
        context.SetEndpoint(new RouteEndpoint(
            _ => Task.CompletedTask,
            RoutePatternFactory.Parse("orders/{id}", new { controller = "Orders", action = "Get" }, parameterPolicies: null),
            order: 0,
            EndpointMetadataCollection.Empty,
            displayName: null));
        return context;
    }

    private sealed class StartedResponseFeature : HttpResponseFeature
    {
        public override bool HasStarted => true;
    }
}
