using Anarchy.Toolkit.Bootstrap.Infrastructure.Entity.Configuration;
using Anarchy.Toolkit.Runtime.Web.Composition;
using Anarchy.Toolkit.Testing.Exceptions;
using Anarchy.Toolkit.Testing.Runtime.Web;
using AwesomeAssertions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using System.Net;

namespace Anarchy.Toolkit.Tests.Unit.Testing.Runtime.Web;

public class RestApiTestCaseBaseTest
{
    [Theory]
    [InlineData("")]
    [InlineData("not JSON")]
    public async Task TestEndpointNativeAsync_DisposesResponseButNotCallerOwnedRequest(string body)
    {
        var responseContent = new TrackingContent(System.Text.Encoding.UTF8.GetBytes(body));
        var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = responseContent };
        using var factory = new LifecycleFactory();
        var testCase = new NativeEndpointTestCase(factory, response);
        var requestContent = new TrackingContent([1, 2, 3]);
        using var request = new HttpRequestMessage(HttpMethod.Post, "https://example.test/items")
        {
            Content = requestContent
        };
        var token = TestContext.Current.CancellationToken;
        if (body.Length == 0)
        {
            await testCase.RunAsync(request, token);
        }
        else
        {
            await Assert.ThrowsAsync<ResponseDeserializationException>(() => testCase.RunAsync(request, token));
        }

        testCase.SentRequest.Should().BeSameAs(request);
        testCase.SentCancellationToken.Should().Be(token);
        responseContent.DisposeCount.Should().Be(1, "the base class owns the response returned by HttpClient");
        requestContent.DisposeCount.Should().Be(0, "the caller still owns the request");
        (await requestContent.ReadAsByteArrayAsync(TestContext.Current.CancellationToken)).Should().Equal(1, 2, 3);
    }

    private sealed class NativeEndpointTestCase(WebApplicationFactory<LifecycleStartup> factory, HttpResponseMessage response)
        : RestApiTestCaseBase<LifecycleStartup, TestAppSettings>(factory, [])
    {
        public HttpRequestMessage? SentRequest { get; private set; }
        public CancellationToken SentCancellationToken { get; private set; }

        public Task RunAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            TestEndpointNativeAsync<object>(request, HttpStatusCode.OK,
                includeAuthorizationToken: false, cancellationToken: cancellationToken);

        protected override Task<HttpResponseMessage> SendNativeRequestAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            SentRequest = request;
            SentCancellationToken = cancellationToken;
            return Task.FromResult(response);
        }
    }

    private sealed class LifecycleFactory : WebApplicationFactory<LifecycleStartup>
    {
        protected override IHostBuilder CreateHostBuilder() => Host.CreateDefaultBuilder()
            .UseContentRoot(AppContext.BaseDirectory)
            .ConfigureWebHostDefaults(builder => builder.UseStartup<LifecycleStartup>());

        protected override IHost CreateHost(IHostBuilder builder) =>
            base.CreateHost(builder.UseContentRoot(AppContext.BaseDirectory));

    }

    public sealed class LifecycleStartup : IWebAppStartup
    {
        public void ConfigureServices(IServiceCollection services)
        {
        }

        public void Configure(IApplicationBuilder app)
        {
        }
    }

    private sealed class TestAppSettings : IAppSettings
    {
    }

    private sealed class TrackingContent(byte[] bytes) : HttpContent
    {
        public int DisposeCount { get; private set; }

        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context) =>
            stream.WriteAsync(bytes).AsTask();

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
