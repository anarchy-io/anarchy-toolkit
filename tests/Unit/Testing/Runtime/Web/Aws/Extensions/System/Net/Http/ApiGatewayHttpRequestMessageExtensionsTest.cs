using Anarchy.Toolkit.Testing.Runtime.Web.Aws.Extensions.System.Net.Http;
using AwesomeAssertions;
using global::System.Net;
using global::System.Net.Http.Headers;
using global::System.Text;

namespace Anarchy.Toolkit.Tests.Unit.Testing.Runtime.Web.Aws.Extensions.System.Net.Http;

public class ApiGatewayHttpRequestMessageExtensionsTest
{
    [Fact]
    public async Task ToApiGatewayProxyRequestAsync_PreservesLegacyUtf8JsonBody()
    {
        const string body = "{\"value\":42}";
        using var request = new HttpRequestMessage(HttpMethod.Post, "items?filter=active")
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json")
        };

        var proxy = await request.ToApiGatewayProxyRequestAsync(TestContext.Current.CancellationToken);

        proxy.Body.Should().Be(body);
        proxy.IsBase64Encoded.Should().BeFalse();
        proxy.Headers["Content-Type"].Should().StartWith("application/json");
        request.RequestUri!.ToString().Should().Be("http://localhost/items?filter=active");
    }

    [Fact]
    public async Task LambdaTranslators_ReadBodyAsTextAndResolveRelativeUri()
    {
        var body = new byte[] { 0x00, 0xff, 0x80, 0x01 };
        var text = Encoding.UTF8.GetString(body);
        var token = TestContext.Current.CancellationToken;
        using var rest = Request();
        using var httpApi = Request();
        using var loadBalancer = Request();

        var restEvent = await rest.ToApiGatewayProxyRequestAsync(token);
        var httpApiEvent = await httpApi.ToApiGatewayHttpApiV2ProxyRequestAsync(token);
        var loadBalancerEvent = await loadBalancer.ToApplicationLoadBalancerRequestAsync(token);

        restEvent.Body.Should().Be(text);
        httpApiEvent.Body.Should().Be(text);
        loadBalancerEvent.Body.Should().Be(text);
        restEvent.IsBase64Encoded.Should().BeFalse();
        httpApiEvent.IsBase64Encoded.Should().BeFalse();
        loadBalancerEvent.IsBase64Encoded.Should().BeFalse();
        foreach (var request in new[] { rest, httpApi, loadBalancer })
        {
            request.RequestUri!.ToString().Should().Be("http://localhost/items?source=test");
        }

        HttpRequestMessage Request() => new(HttpMethod.Post, "items?source=test") { Content = new ByteArrayContent(body) };
    }

    [Fact]
    public async Task ToApiGatewayProxyRequestAsync_PropagatesCancellationToken()
    {
        using var source = new CancellationTokenSource();
        var content = new TrackingContent([1, 2, 3]);
        using var request = new HttpRequestMessage(HttpMethod.Post, "https://example.test/items") { Content = content };

        await request.ToApiGatewayProxyRequestAsync(source.Token);

        content.ReadCancellationToken.Should().Be(source.Token);
    }

    private sealed class TrackingContent(byte[] bytes) : HttpContent
    {
        public CancellationToken ReadCancellationToken { get; private set; }

        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context) =>
            SerializeToStreamAsync(stream, context, default);

        protected override async Task SerializeToStreamAsync(Stream stream, TransportContext? context,
                                                            CancellationToken cancellationToken)
        {
            ReadCancellationToken = cancellationToken;
            await stream.WriteAsync(bytes, cancellationToken);
        }

        protected override bool TryComputeLength(out long length)
        {
            length = bytes.Length;
            return true;
        }
    }
}
