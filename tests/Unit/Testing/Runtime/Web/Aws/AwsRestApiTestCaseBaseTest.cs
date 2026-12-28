using Anarchy.Toolkit.Bootstrap.Infrastructure.Entity.Configuration;
using Anarchy.Toolkit.Runtime.Web.Aws;
using Anarchy.Toolkit.Runtime.Web.Composition;
using Anarchy.Toolkit.Testing.Runtime.Web.Aws;
using AwesomeAssertions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using System.Net;
using System.Net.Http.Headers;
using System.Text;

namespace Anarchy.Toolkit.Tests.Unit.Testing.Runtime.Web.Aws;

public class AwsRestApiTestCaseBaseTest
{
    [Fact]
    public async Task TestEndpointPreservingPayloadAsync_PreservesBodyAndMetadataWhileOwningOnlyLocalCopiesAndResponse()
    {
        var body = new byte[] { 0x00, 0xff, 0x80, 0x01 };
        var nativeResponseContent = new TrackingContent("{\"Value\":42}"u8.ToArray());
        var nativeResponse = new HttpResponseMessage(HttpStatusCode.OK) { Content = nativeResponseContent };
        using var factory = new PairFactory();
        var testCase = new PairEndpointTestCase(new PairLambdaEntryPoint(), factory, nativeResponse);
        var callerContent = new TrackingContent(body);
        callerContent.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        callerContent.Headers.ContentDisposition = new ContentDispositionHeaderValue("attachment") { FileName = "payload.bin" };
        using var request = new HttpRequestMessage(HttpMethod.Post, "https://example.test/items")
        {
            Content = callerContent
        };
        request.Headers.TryAddWithoutValidation("X-Test", "value");
        var token = TestContext.Current.CancellationToken;
        var result = await testCase.RunPreservingAsync(request, token);

        result!.Value.Should().Be(42);
        testCase.Body.Should().Equal(body);
        testCase.SentRequest!.Content!.Headers.ContentType!.MediaType.Should().Be("application/octet-stream");
        testCase.SentRequest.Content.Headers.ContentDisposition!.FileName.Should().Be("payload.bin");
        testCase.SentRequest.Headers.GetValues("X-Test").Should().Equal("value");
        testCase.SentToken.Should().Be(token);
        PairLifecycleStartup.Body.Should().Equal(body);
        PairLifecycleStartup.ContentType.Should().Be("application/octet-stream");
        PairLifecycleStartup.ContentDisposition.Should().Contain("payload.bin");
        PairLifecycleStartup.TestHeader.Should().Be("value");
        callerContent.DisposeCount.Should().Be(0, "the test base does not own the caller's request");
        (await callerContent.ReadAsByteArrayAsync(TestContext.Current.CancellationToken)).Should().Equal(body);
        nativeResponseContent.DisposeCount.Should().Be(1, "the native response belongs to the test base");
        Func<Task<byte[]>> readDisposedClone = () =>
            testCase.SentRequest.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken);
        await readDisposedClone.Should().ThrowAsync<ObjectDisposedException>("the local native clone is disposed");
    }

    [Fact]
    public async Task TestEndpointAsync_SendsBodyAsUtf8JsonWithoutContentHeaders()
    {
        using var factory = new PairFactory();
        var testCase = new PairEndpointTestCase(new PairLambdaEntryPoint(), factory,
            new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{\"Value\":42}") });
        using var request = new HttpRequestMessage(HttpMethod.Post, "https://example.test/items")
        {
            Content = new StringContent("text", Encoding.UTF8, "text/plain")
        };
        request.Content.Headers.ContentDisposition = new ContentDispositionHeaderValue("attachment");

        await testCase.RunAsync(request, TestContext.Current.CancellationToken);

        testCase.SentRequest!.Content!.Headers.ContentType!.ToString().Should().Be("application/json; charset=utf-8");
        testCase.SentRequest.Content.Headers.ContentDisposition.Should().BeNull();
        PairLifecycleStartup.Body.Should().Equal("text"u8.ToArray());
        PairLifecycleStartup.ContentType.Should().Be("application/json; charset=utf-8");
        PairLifecycleStartup.ContentDisposition.Should().BeNullOrEmpty();
    }

    private sealed class PairEndpointTestCase(
        AwsWebAppEntryPointBase<PairLifecycleStartup> entryPoint,
        WebApplicationFactory<PairLifecycleStartup> factory,
        HttpResponseMessage nativeResponse)
        : AwsRestApiTestCaseBase<PairLifecycleStartup, TestAppSettings>(entryPoint, factory, [])
    {
        public HttpRequestMessage? SentRequest { get; private set; }
        public byte[] Body { get; private set; } = [];
        public CancellationToken SentToken { get; private set; }

        public Task<PairResponse?> RunAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            TestEndpointAsync<PairResponse>(request, HttpStatusCode.OK,
                includeAuthorizationToken: false, cancellationToken: cancellationToken);

        public Task<PairResponse?> RunPreservingAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            TestEndpointPreservingPayloadAsync<PairResponse>(request, HttpStatusCode.OK,
                includeAuthorizationToken: false, cancellationToken: cancellationToken);

        protected override async Task<HttpResponseMessage> SendNativeRequestAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            SentRequest = request;
            SentToken = cancellationToken;
            Body = await request.Content!.ReadAsByteArrayAsync(cancellationToken);
            return nativeResponse;
        }
    }

    private sealed class PairLambdaEntryPoint : AwsWebAppEntryPointBase<PairLifecycleStartup>
    {
        protected override void RegisterSnapshotHooks(Func<ValueTask> beforeSnapshot, Func<ValueTask> afterRestore)
        {
        }
    }

    private sealed class PairFactory : WebApplicationFactory<PairLifecycleStartup>
    {
        protected override IHostBuilder CreateHostBuilder() => Host.CreateDefaultBuilder()
            .UseContentRoot(AppContext.BaseDirectory)
            .ConfigureWebHostDefaults(builder => builder.UseStartup<PairLifecycleStartup>());

        protected override IHost CreateHost(IHostBuilder builder) =>
            base.CreateHost(builder.UseContentRoot(AppContext.BaseDirectory));
    }

    public sealed class PairLifecycleStartup : IWebAppStartup
    {
        public static byte[] Body { get; private set; } = [];
        public static string? ContentType { get; private set; }
        public static string? ContentDisposition { get; private set; }
        public static string? TestHeader { get; private set; }

        public void ConfigureServices(IServiceCollection services)
        {
        }

        public void Configure(IApplicationBuilder app) =>
            app.Run(async context => {
                using var stream = new MemoryStream();
                await context.Request.Body.CopyToAsync(stream, context.RequestAborted);
                Body = stream.ToArray();
                ContentType = context.Request.ContentType;
                ContentDisposition = context.Request.Headers.ContentDisposition;
                TestHeader = context.Request.Headers["X-Test"];
                context.Response.ContentType = "application/json";
                await context.Response.WriteAsync("{\"Value\":42}", context.RequestAborted);
            });
    }

    private sealed class TestAppSettings : IAppSettings
    {
    }

    private sealed record PairResponse(int Value);

    private sealed class TrackingContent(byte[] bytes) : HttpContent
    {
        public int DisposeCount { get; private set; }

        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context) =>
            SerializeToStreamAsync(stream, context, default);

        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context,
                                                      CancellationToken cancellationToken) =>
            stream.WriteAsync(bytes, cancellationToken).AsTask();

        protected override bool TryComputeLength(out long length)
        {
            length = bytes.Length;
            return true;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                DisposeCount++;
            }

            base.Dispose(disposing);
        }
    }
}
