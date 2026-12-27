using Amazon.Lambda.APIGatewayEvents;
using Amazon.Lambda.Core.ResponseStreaming;
using Amazon.Lambda.TestUtilities;
using Anarchy.Toolkit.Core.Service.Host;
using Anarchy.Toolkit.Runtime.Web.Aws;
using Anarchy.Toolkit.Runtime.Web.Composition;
using Anarchy.Toolkit.Runtime.Web.Extensions.Microsoft.AspNetCore.Builder;
using Anarchy.Toolkit.Testing.Runtime.Web.Aws;
using Anarchy.Toolkit.Testing.Runtime.Web.Aws.Extensions.Anarchy.Toolkit.Runtime.Web.Aws;
using Anarchy.Toolkit.Tests.Unit.Runtime.Host.Fixture;
using AwesomeAssertions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using System.Text;

namespace Anarchy.Toolkit.Tests.Unit.Runtime.Web.Aws;

public class AwsWebAppMultiTriggerEntryPointBaseTest
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public static TheoryData<LambdaTrigger> Triggers => [LambdaTrigger.RestApi, LambdaTrigger.HttpApiV2, LambdaTrigger.ApplicationLoadBalancer];

    [Theory]
    [MemberData(nameof(Triggers))]
    public async Task Handler_ServesTheHealthEndpointThroughEachTrigger(LambdaTrigger trigger)
    {
        var entryPoint = new EntryPoint();

        var response = await entryPoint.InvokeAsync(new HttpRequestMessage(HttpMethod.Get, "/health/instance"), trigger, Ct);

        response.StatusCode.Should().Be(200);
        response.Body.Should().Be("{\"status\":\"healthy\"}");
        entryPoint.HostsBuilt.Should().Be(1);
    }

    [Theory]
    [MemberData(nameof(Triggers))]
    public async Task Handler_RoundTripsAGraphQlStylePost(LambdaTrigger trigger)
    {
        var entryPoint = new EntryPoint();
        var request = new HttpRequestMessage(HttpMethod.Post, "/graphql?op=orders")
        {
            Content = new StringContent("{\"query\":\"{ orders { id } }\"}", Encoding.UTF8, "application/json")
        };

        var response = await entryPoint.InvokeAsync(request, trigger, Ct);

        response.StatusCode.Should().Be(200);
        response.Body.Should().Be("POST orders {\"query\":\"{ orders { id } }\"}");
        response.Headers["X-Amzn-Trace-Id-Seen"].Should().Be("false");
    }

    [Fact]
    public async Task Handlers_BuildOneHostPerInvokedTrigger()
    {
        var entryPoint = new EntryPoint();

        entryPoint.HostsBuilt.Should().Be(0, "no host is built before the first invocation");
        await entryPoint.InvokeAsync(new HttpRequestMessage(HttpMethod.Get, "/health/instance"), LambdaTrigger.HttpApiV2, Ct);
        await entryPoint.InvokeAsync(new HttpRequestMessage(HttpMethod.Get, "/health/instance"), LambdaTrigger.HttpApiV2, Ct);
        entryPoint.HostsBuilt.Should().Be(1);
        entryPoint.HostsCreated.Should().Be(1);

        await entryPoint.InvokeAsync(new HttpRequestMessage(HttpMethod.Get, "/health/instance"), LambdaTrigger.RestApi, Ct);
        entryPoint.HostsBuilt.Should().Be(2);
    }

    [Theory]
    [MemberData(nameof(Triggers))]
    public async Task Handler_FlushesTheRecorderOncePerInvocation_EvenWhenTheFlushFails(LambdaTrigger trigger)
    {
        var entryPoint = new EntryPoint();

        await entryPoint.InvokeAsync(new HttpRequestMessage(HttpMethod.Get, "/health/instance"), trigger, Ct);
        await entryPoint.InvokeAsync(new HttpRequestMessage(HttpMethod.Get, "/health/instance"), trigger, Ct);
        entryPoint.Recorder.FailFlush = true;
        var response = await entryPoint.InvokeAsync(new HttpRequestMessage(HttpMethod.Get, "/health/instance"), trigger, Ct);

        response.StatusCode.Should().Be(200);
        entryPoint.Recorder.Flushes.Should().Be(3);
    }

    [Theory]
    [InlineData("MyApi::MyApi.EntryPointLambda::HttpApiV2HandlerAsync", 1)]
    [InlineData("unknown", 0)]
    public async Task SnapshotHooks_BuildTheDeployedTriggersHostAndRunTheParticipants(string handler, int hosts)
    {
        var previous = Environment.GetEnvironmentVariable("_HANDLER");
        try
        {
            Environment.SetEnvironmentVariable("_HANDLER", handler);
            var entryPoint = new EntryPoint();
            entryPoint.Hooks.Registrations.Should().Be(1);

            await entryPoint.Hooks.SnapshotAsync();
            await entryPoint.Hooks.RestoreAsync();

            entryPoint.HostsCreated.Should().Be(hosts);
            entryPoint.Hooks.Calls.Should().Equal(hosts == 0 ? [] : ["before", "after"]);
            var response = await entryPoint.InvokeAsync(new HttpRequestMessage(HttpMethod.Get, "/health/instance"), LambdaTrigger.HttpApiV2, Ct);
            response.StatusCode.Should().Be(200);
            entryPoint.HostsCreated.Should().Be(1, "the host built for the snapshot serves the invocations");
        }
        finally
        {
            Environment.SetEnvironmentVariable("_HANDLER", previous);
        }
    }

    [Fact]
    public async Task RestEntryPoint_RunsTheParticipantsAroundASnapshot()
    {
        var entryPoint = new RestEntryPoint();

        entryPoint.Hooks.Registrations.Should().Be(1);
        await entryPoint.Hooks.SnapshotAsync();
        await entryPoint.Hooks.RestoreAsync();

        entryPoint.Hooks.Calls.Should().Equal("before", "after");
    }

    [Fact]
    public async Task RestEntryPoint_FlushesTheRecorderOncePerInvocation()
    {
        var entryPoint = new RestEntryPoint();

        await entryPoint.FunctionHandlerAsync(new APIGatewayProxyRequest { HttpMethod = "GET", Path = "/health/instance" }, new TestLambdaContext());
        await entryPoint.FunctionHandlerAsync(new APIGatewayProxyRequest { HttpMethod = "GET", Path = "/health/instance" }, new TestLambdaContext());

        RestEntryPoint.Recorder.Flushes.Should().Be(2);
    }

    [Fact]
    public async Task ResponseStreaming_SendsEachFlushedItemBeforeTheResponseEnds()
    {
        var entryPoint = new EntryPoint(streaming: true);

        var response = await entryPoint.InvokeAsync(new HttpRequestMessage(HttpMethod.Get, "/stream"), LambdaTrigger.HttpApiV2, Ct)
            .WaitAsync(TimeSpan.FromSeconds(10), Ct);

        response.Body.Should().BeNull("a streamed response is written to the stream");
        entryPoint.Stream.Text.Should().Be("{\"item\":1}\n{\"item\":2}\n");
        entryPoint.Stream.WritesBeforeSecondItem.Should().BeGreaterThan(0, "the first item reached the client before the second was produced");
    }

    private sealed class EntryPoint(bool streaming = false) : AwsWebAppMultiTriggerEntryPointBase<TriggerStartup>
    {
        public FlushCountingRecorder Recorder { get; } = new();

        public RecordingStream Stream { get; } = new();

        public SnapshotHooks Hooks { get; } = new();

        public int HostsCreated { get; private set; }

        protected override void RegisterSnapshotHooks(Func<ValueTask> beforeSnapshot, Func<ValueTask> afterRestore) =>
            Hooks.Register(beforeSnapshot, afterRestore);

        protected override bool ResponseStreaming => streaming;

        protected override void ConfigureWebHostBuilder(IWebHostBuilder builder) =>
            builder.ConfigureServices(services => services.AddSingleton(Recorder.Telemetry).AddSingleton(Stream)
                .AddSingleton<IProcessSnapshotParticipant>(Hooks));

        protected override Stream? CreateResponseStream(HttpResponseStreamPrelude prelude) => Stream;

        protected override void OnHostCreated(IHost host) => HostsCreated++;
    }

    private sealed class RestEntryPoint : AwsWebAppEntryPointBase<TriggerStartup>
    {
        public static FlushCountingRecorder Recorder { get; } = new();

        public SnapshotHooks Hooks { get; } = new();

        protected override void RegisterSnapshotHooks(Func<ValueTask> beforeSnapshot, Func<ValueTask> afterRestore) =>
            Hooks.Register(beforeSnapshot, afterRestore);

        protected override void ConfigureWebHostBuilder(IWebHostBuilder builder) =>
            builder.ConfigureServices(services => services.AddSingleton(Recorder.Telemetry).AddSingleton(new RecordingStream())
                .AddSingleton<IProcessSnapshotParticipant>(Hooks));
    }

    /// <summary>Records what a streamed response writes, and when.</summary>
    public sealed class RecordingStream : MemoryStream
    {
        public TaskCompletionSource FirstItemReceived { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public int WritesBeforeSecondItem { get; set; }

        public string Text => Encoding.UTF8.GetString(ToArray());

        public override async Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
        {
            await base.WriteAsync(buffer, offset, count, cancellationToken);
            Received();
        }

        public override async ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
        {
            await base.WriteAsync(buffer, cancellationToken);
            Received();
        }

        public override void Write(byte[] buffer, int offset, int count)
        {
            base.Write(buffer, offset, count);
            Received();
        }

        private void Received()
        {
            if (Text.Contains("\"item\":1", StringComparison.Ordinal))
            {
                FirstItemReceived.TrySetResult();
            }
        }

        protected override void Dispose(bool disposing)
        {
            // The Lambda runtime owns the stream; keep the content readable for the assertions.
        }
    }

    private sealed class TriggerStartup(IHostEnvironment environment, IConfiguration configuration) : IWebAppStartup
    {
        public void ConfigureServices(IServiceCollection services)
        {
            _ = (environment, configuration);
            services.AddRouting();
        }

        public void Configure(IApplicationBuilder app)
        {
            app.UseToolkitHealthEndpoints();
            app.UseRouting();
            app.UseEndpoints(endpoints => {
                endpoints.MapPost("/graphql", async context => {
                    using var reader = new StreamReader(context.Request.Body);
                    var body = await reader.ReadToEndAsync(context.RequestAborted);
                    context.Response.Headers["X-Amzn-Trace-Id-Seen"] = context.Request.Headers.ContainsKey("X-Amzn-Trace-Id") ? "true" : "false";
                    await context.Response.WriteAsync($"{context.Request.Method} {context.Request.Query["op"]} {body}", context.RequestAborted);
                });
                endpoints.MapGet("/stream", async context => {
                    var stream = context.RequestServices.GetRequiredService<RecordingStream>();
                    context.Response.ContentType = "application/x-ndjson";
                    await context.Response.WriteAsync("{\"item\":1}\n", context.RequestAborted);
                    await context.Response.Body.FlushAsync(context.RequestAborted);
                    // The second item is produced only once the first reached the client.
                    await stream.FirstItemReceived.Task.WaitAsync(TimeSpan.FromSeconds(5), context.RequestAborted);
                    stream.WritesBeforeSecondItem = stream.Text.Length;
                    await context.Response.WriteAsync("{\"item\":2}\n", context.RequestAborted);
                });
            });
        }
    }
}
