using Amazon.Lambda.Core.ResponseStreaming;
using Anarchy.Toolkit.Runtime.Web.Aws;
using Anarchy.Toolkit.Runtime.Web.Composition;
using Anarchy.Toolkit.Testing.Runtime.Web.Aws;
using Anarchy.Toolkit.Testing.Runtime.Web.Aws.Extensions.Anarchy.Toolkit.Runtime.Web.Aws;
using AwesomeAssertions;
using global::System.Net.Http.Headers;
using global::System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace Anarchy.Toolkit.Tests.Unit.Testing.Runtime.Web.Aws.Extensions;

public class AwsWebAppMultiTriggerEntryPointExtensionsTest
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public static TheoryData<LambdaTrigger> Triggers => [LambdaTrigger.RestApi, LambdaTrigger.HttpApiV2, LambdaTrigger.ApplicationLoadBalancer];

    [Theory]
    [MemberData(nameof(Triggers))]
    public async Task InvokeEnrichedAsync_KeepsHeaderValuesAndCookiesInOrder(LambdaTrigger trigger)
    {
        var entryPoint = new EntryPoint();

        using var request = new HttpRequestMessage(HttpMethod.Get, "/headers");
        var response = await entryPoint.InvokeEnrichedAsync(request, trigger, Ct);

        response.Response.StatusCode.Should().Be(200);
        string[] cookies = ["a=1", "b=2"];
        if (trigger == LambdaTrigger.HttpApiV2)
        {
            response.Cookies.Should().Equal(cookies);
            response.MultiValueHeaders.Should().NotContainKey("Set-Cookie");
        }
        else if (trigger == LambdaTrigger.RestApi)
        {
            response.Cookies.Should().BeEmpty();
            response.MultiValueHeaders["set-cookie"].Should().Equal(cookies);
        }
        else
        {
            response.Cookies.Should().BeEmpty();
            response.MultiValueHeaders["set-cookie"].Should().Equal("a=1");
        }

        string[] values = trigger switch
        {
            LambdaTrigger.RestApi => ["one", "two"],
            LambdaTrigger.ApplicationLoadBalancer => ["one"],
            _ => ["one,two"]
        };
        response.MultiValueHeaders["x-multi"].Should().Equal(values);
        response.Response.Headers["X-Multi"].Should().Be(string.Join(',', values));
    }

    [Theory]
    [MemberData(nameof(Triggers))]
    public async Task InvokeEnrichedAsync_RoundTripsBinaryBodies(LambdaTrigger trigger)
    {
        var entryPoint = new EntryPoint();
        var bytes = new byte[] { 0x00, 0xff, 0x80, 0x01 };

        var response = await entryPoint.InvokeEnrichedAsync(Echo(new ByteArrayContent(bytes), "application/octet-stream"), trigger, Ct);
        var legacy = await entryPoint.InvokeAsync(Echo(new ByteArrayContent(bytes), "application/octet-stream"), trigger, Ct);

        response.IsBase64Encoded.Should().BeTrue();
        response.Response.Body.Should().Be(Convert.ToBase64String(bytes));
        response.GetBodyBytes().Should().Equal(bytes);
        legacy.Body.Should().NotBe(response.Response.Body, "InvokeAsync sends the body as text");
    }

    [Theory]
    [MemberData(nameof(Triggers))]
    public async Task InvokeEnrichedAsync_DoesNotDecodeTextBodies(LambdaTrigger trigger)
    {
        var entryPoint = new EntryPoint();
        // Valid base64 as text, which must not be decoded.
        const string text = "dGV4dA==";

        var response = await entryPoint.InvokeEnrichedAsync(Echo(new StringContent(text), "text/plain"), trigger, Ct);

        response.IsBase64Encoded.Should().BeFalse();
        response.Response.Body.Should().Be(text);
        response.GetBodyBytes().Should().Equal(Encoding.UTF8.GetBytes(text));
    }

    [Theory]
    [MemberData(nameof(Triggers))]
    public async Task Invoke_ResolvesRelativeUriOnTheRequestOnlyInLegacyMode(LambdaTrigger trigger)
    {
        var entryPoint = new EntryPoint();
        using var legacy = Echo(new StringContent("text"), "text/plain");
        using var enriched = Echo(new StringContent("text"), "text/plain");

        var legacyResponse = await entryPoint.InvokeAsync(legacy, trigger, Ct);
        await entryPoint.InvokeEnrichedAsync(enriched, trigger, Ct);

        legacyResponse.Body.Should().Be("text");
        legacy.RequestUri!.ToString().Should().Be("http://localhost/echo");
        enriched.RequestUri!.ToString().Should().Be("echo");
    }

    [Theory]
    [InlineData(LambdaTrigger.RestApi)]
    [InlineData(LambdaTrigger.HttpApiV2)]
    public async Task InvokeEnrichedAsync_WhenStreamed_HasNoBody(LambdaTrigger trigger)
    {
        var entryPoint = new EntryPoint(streaming: true);

        var response = await entryPoint.InvokeEnrichedAsync(new HttpRequestMessage(HttpMethod.Get, "/headers"), trigger, Ct);

        response.Response.StatusCode.Should().Be(0);
        response.Response.Body.Should().BeNull();
        response.GetBodyBytes().Should().BeNull();
        response.MultiValueHeaders.Should().BeEmpty();
        response.Cookies.Should().BeEmpty();
        response.IsBase64Encoded.Should().BeFalse();
    }

    private static HttpRequestMessage Echo(HttpContent content, string contentType)
    {
        content.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        return new HttpRequestMessage(HttpMethod.Post, "echo") { Content = content };
    }

    private sealed class EntryPoint(bool streaming = false) : AwsWebAppMultiTriggerEntryPointBase<EchoStartup>
    {
        protected override bool ResponseStreaming => streaming;

        protected override void RegisterSnapshotHooks(Func<ValueTask> beforeSnapshot, Func<ValueTask> afterRestore)
        {
        }

        protected override Stream? CreateResponseStream(HttpResponseStreamPrelude prelude) => new MemoryStream();
    }

    private sealed class EchoStartup : IWebAppStartup
    {
        public void ConfigureServices(IServiceCollection services) => services.AddRouting();

        public void Configure(IApplicationBuilder app)
        {
            app.UseRouting();
            app.UseEndpoints(endpoints => {
                endpoints.MapGet("/headers", context => {
                    context.Response.Headers.Append("X-Multi", new[] { "one", "two" });
                    context.Response.Headers.Append("Set-Cookie", new[] { "a=1", "b=2" });
                    return context.Response.WriteAsync("ok", context.RequestAborted);
                });
                endpoints.MapPost("/echo", async context => {
                    context.Response.ContentType = context.Request.ContentType;
                    await context.Request.Body.CopyToAsync(context.Response.Body, context.RequestAborted);
                });
            });
        }
    }
}
