using Anarchy.Toolkit.Testing.Extensions.System.Net.Http;
using AwesomeAssertions;
using System.Net;
using System.Net.Http.Headers;
using System.Text;

namespace Anarchy.Toolkit.Tests.Unit.Testing.Extensions.System.Net.Http;

public class HttpRequestMessageExtensionsTest
{
    [Fact]
    public async Task Clone_WithReplacementBody_PreservesLegacyJsonDefaults()
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "https://example.test/items")
        {
            Version = HttpVersion.Version20,
            VersionPolicy = HttpVersionPolicy.RequestVersionExact,
            Content = new ByteArrayContent([0xff])
        };
        request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        request.Content.Headers.ContentEncoding.Add("gzip");

        using var clone = request.Clone("{\"value\":42}");
        var body = await clone.Content!.ReadAsByteArrayAsync(TestContext.Current.CancellationToken);

        body.Should().Equal(Encoding.UTF8.GetBytes("{\"value\":42}"));
        clone.Version.Should().Be(HttpVersion.Version20);
        clone.VersionPolicy.Should().Be(HttpVersionPolicy.RequestVersionOrLower);
        clone.Content.Headers.ContentType!.MediaType.Should().Be("application/json");
        clone.Content.Headers.ContentType.CharSet.Should().Be("utf-8");
        clone.Content.Headers.ContentEncoding.Should().BeEmpty("a replacement body keeps the legacy JSON defaults");
    }

    [Fact]
    public async Task CloneAsync_PreservesNonJsonBodyMetadataAndDoesNotOwnSourceContent()
    {
        var bytes = new byte[] { 0x00, 0xff, 0x80, 0x01 };
        var content = new TrackingContent(bytes);
        content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        content.Headers.ContentEncoding.Add("identity");
        content.Headers.ContentDisposition = new ContentDispositionHeaderValue("attachment") { FileName = "payload.bin" };
        var option = new HttpRequestOptionsKey<string>("test-option");
        using var request = new HttpRequestMessage(HttpMethod.Patch, "https://example.test/items?source=test")
        {
            Version = HttpVersion.Version20,
            VersionPolicy = HttpVersionPolicy.RequestVersionExact,
            Content = content
        };
        request.Headers.TryAddWithoutValidation("X-Test", "value");
        request.Options.Set(option, "option-value");

        using var clone = await request.CloneAsync(TestContext.Current.CancellationToken);
        var clonedBytes = await clone.Content!.ReadAsByteArrayAsync(TestContext.Current.CancellationToken);

        clonedBytes.Should().Equal(bytes);
        clone.Method.Should().Be(request.Method);
        clone.RequestUri.Should().Be(request.RequestUri);
        clone.Version.Should().Be(HttpVersion.Version20);
        clone.VersionPolicy.Should().Be(HttpVersionPolicy.RequestVersionExact);
        clone.Headers.GetValues("X-Test").Should().Equal("value");
        clone.Options.TryGetValue(option, out var optionValue).Should().BeTrue();
        optionValue.Should().Be("option-value");
        clone.Content.Headers.ContentType.Should().BeEquivalentTo(content.Headers.ContentType);
        clone.Content.Headers.ContentEncoding.Should().Equal("identity");
        clone.Content.Headers.ContentDisposition.Should().BeEquivalentTo(content.Headers.ContentDisposition);
        ReferenceEquals(clone.Content, content).Should().BeFalse();

        clone.Dispose();
        content.DisposeCount.Should().Be(0, "the clone does not own the caller's content");
        (await content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken)).Should().Equal(bytes);
    }

    [Fact]
    public async Task CloneAsync_PropagatesCancellationTokenToContentRead()
    {
        using var source = new CancellationTokenSource();
        var token = source.Token;
        var content = new TrackingContent([1, 2, 3]);
        using var request = new HttpRequestMessage(HttpMethod.Post, "https://example.test/items") { Content = content };

        using var clone = await request.CloneAsync(token);

        content.ReadCancellationToken.Should().Be(token);
    }

    private sealed class TrackingContent(byte[] bytes) : HttpContent
    {
        public int DisposeCount { get; private set; }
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
