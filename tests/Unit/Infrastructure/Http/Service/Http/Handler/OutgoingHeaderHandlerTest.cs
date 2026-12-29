using Anarchy.Toolkit.Infrastructure.Http.Service.Http.Handler;
using Anarchy.Toolkit.Testing.Fake.Http;
using AwesomeAssertions;
using System.Net;
using System.Net.Http.Headers;

namespace Anarchy.Toolkit.Tests.Unit.Infrastructure.Http.Service.Http.Handler;

public class OutgoingHeaderHandlerTest
{
    private const string HeaderName = "X-Outgoing-Context";

    [Fact]
    public async Task SendAsync_WithValue_ForwardsItAndRemovesItAfterSuccess()
    {
        var sends = new List<string[]>();
        var pendingResponse = new TaskCompletionSource<HttpResponseMessage>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        using var invoker = CreateInvoker(() => "ambient", sends, () => pendingResponse.Task);
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://example.test/");

        var pendingSend = invoker.SendAsync(request, TestContext.Current.CancellationToken);
        var valuesDuringSend = ReadValues(request);
        pendingResponse.SetResult(new HttpResponseMessage(HttpStatusCode.OK));
        using var response = await pendingSend;

        sends.Should().ContainSingle().Which.Should().Equal("ambient");
        valuesDuringSend.Should().Equal("ambient");
        request.Headers.Contains(HeaderName).Should().BeFalse();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("first\r\nsecond")]
    [InlineData("first\tsecond")]
    [InlineData("first\0second")]
    [InlineData("first\u007Fsecond")]
    public async Task SendAsync_WithNullBlankOrControlCharacterValue_SkipsHeader(string? value)
    {
        var sends = new List<string[]>();
        using var invoker = CreateInvoker(() => value, sends);
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://example.test/");

        using var response = await invoker.SendAsync(request, TestContext.Current.CancellationToken);

        sends.Should().ContainSingle().Which.Should().BeEmpty();
        request.Headers.Contains(HeaderName).Should().BeFalse();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SendAsync_WithExistingHeader_PreservesAllCallerValues(bool isContentHeader)
    {
        var sends = new List<string[]>();
        using var invoker = CreateInvoker(() => "ambient", sends);
        var content = new StringContent("body");
        using var request = new HttpRequestMessage(HttpMethod.Post, "https://example.test/") { Content = content };
        HttpHeaders headers = isContentHeader ? content.Headers : request.Headers;
        string[] callerValues = ["caller-first", "caller-second"];
        headers.Add("x-outgoing-context", callerValues);

        using var response = await invoker.SendAsync(request, TestContext.Current.CancellationToken);

        var expectedRequestValues = isContentHeader ? Array.Empty<string>() : callerValues;
        sends.Should().ContainSingle().Which.Should().Equal(expectedRequestValues);
        headers.GetValues(HeaderName).Should().Equal(callerValues);
    }

    [Fact]
    public async Task SendAsync_WhenInnerSendThrows_PropagatesFailureAndRemovesAddedHeader()
    {
        var expected = new HttpRequestException("send failed");
        var sends = new List<string[]>();
        using var invoker = CreateInvoker(() => "ambient", sends,
            () => Task.FromException<HttpResponseMessage>(expected));
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://example.test/");
        request.Headers.Add("X-Caller-Context", "caller");

        var failure = await Assert.ThrowsAsync<HttpRequestException>(
            () => invoker.SendAsync(request, TestContext.Current.CancellationToken));

        failure.Should().BeSameAs(expected);
        sends.Should().ContainSingle().Which.Should().Equal("ambient");
        request.Headers.Contains(HeaderName).Should().BeFalse();
        request.Headers.GetValues("X-Caller-Context").Should().Equal("caller");
    }

    [Fact]
    public async Task SendAsync_WhenRequestIsSentAgain_ReadsCurrentValue()
    {
        var value = "first";
        var sends = new List<string[]>();
        using var invoker = CreateInvoker(() => value, sends);
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://example.test/");

        using var first = await invoker.SendAsync(request, TestContext.Current.CancellationToken);
        value = "second";
        using var second = await invoker.SendAsync(request, TestContext.Current.CancellationToken);

        sends.Should().HaveCount(2);
        sends[0].Should().Equal("first");
        sends[1].Should().Equal("second");
        request.Headers.Contains(HeaderName).Should().BeFalse();
    }

    [Fact]
    public void Send_WithValue_ForwardsItAndRemovesItAfterSuccess()
    {
        string[] sentValues = [];
        using var invoker = new HttpMessageInvoker(new OutgoingHeaderHandler(HeaderName, () => "ambient")
        {
            InnerHandler = DelegateHttpMessageHandler.FromSynchronous((outgoingRequest, _) => {
                sentValues = ReadValues(outgoingRequest);
                return new HttpResponseMessage(HttpStatusCode.OK);
            })
        });
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://example.test/");

        using var response = invoker.Send(request, TestContext.Current.CancellationToken);

        sentValues.Should().Equal("ambient");
        request.Headers.Contains(HeaderName).Should().BeFalse();
    }

    private static HttpMessageInvoker CreateInvoker(Func<string?> value, List<string[]> sends,
                                                    Func<Task<HttpResponseMessage>>? respond = null) =>
        new(new OutgoingHeaderHandler(HeaderName, value)
        {
            InnerHandler = new DelegateHttpMessageHandler((request, _) => {
                sends.Add(ReadValues(request));
                return respond?.Invoke() ?? Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
            })
        });

    private static string[] ReadValues(HttpRequestMessage request) =>
        request.Headers.NonValidated.TryGetValues(HeaderName, out var values) ? values.ToArray() : [];
}
