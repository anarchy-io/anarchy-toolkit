using Anarchy.Toolkit.Infrastructure.Http.Service.Http.Handler;
using AwesomeAssertions;
using System.Net;

namespace Anarchy.Toolkit.Tests.Unit.Infrastructure.Http.Service.Http.Handler;

public class HttpTimeoutHandlerTest
{
    [Fact]
    public async Task SendAsync_WhenInnerHandlerSucceeds_ReturnsItsResponse()
    {
        using var expected = new HttpResponseMessage(HttpStatusCode.Accepted);
        using var invoker = CreateInvoker((_, _) => Task.FromResult(expected));
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://example.test/");

        using var response = await invoker.SendAsync(request, TestContext.Current.CancellationToken);

        response.Should().BeSameAs(expected);
    }

    [Fact]
    public async Task SendAsync_WhenAlreadyCanceled_PropagatesCancellation()
    {
        using var source = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        await source.CancelAsync();
        using var invoker = CreateInvoker(WaitForCancellationAsync);
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://example.test/");

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => invoker.SendAsync(request, source.Token));
    }

    [Fact]
    public async Task SendAsync_WhenCallerCancelsInFlight_PropagatesCancellation()
    {
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var source = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        using var invoker = CreateInvoker(async (request, token) => {
            started.SetResult();
            return await WaitForCancellationAsync(request, token);
        });
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://example.test/");

        var pending = invoker.SendAsync(request, source.Token);
        await started.Task.WaitAsync(TestContext.Current.CancellationToken);
        await source.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending);
    }

    [Fact]
    public async Task SendAsync_WhenInnerHandlerCancelsWithoutTimeout_PropagatesTheException()
    {
        var expected = new OperationCanceledException("inner cancellation");
        using var invoker = CreateInvoker((_, _) => Task.FromException<HttpResponseMessage>(expected));
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://example.test/");

        var actual = await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => invoker.SendAsync(request, TestContext.Current.CancellationToken));

        actual.Should().BeSameAs(expected);
    }

    [Fact]
    public async Task SendAsync_WhenInnerHandlerReportsTimeout_ReturnsGatewayTimeout()
    {
        using var handler = new HttpTimeoutHandler
        {
            InnerHandler = new CallbackHandler((_, _) => Task.FromException<HttpResponseMessage>(
                new OperationCanceledException("timeout", new TimeoutException())))
        };
        using var invoker = new HttpMessageInvoker(handler, disposeHandler: false);
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://example.test/");

        using var response = await invoker.SendAsync(request, TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.GatewayTimeout);
        (await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).Should().Be("{}");
    }

    [Fact]
    public async Task SendAsync_WhenCallerCancelsAndInnerHandlerReportsTimeout_PropagatesCancellation()
    {
        using var source = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var expected = new OperationCanceledException("timeout", new TimeoutException());
        using var invoker = CreateInvoker((_, _) => {
            source.Cancel();
            return Task.FromException<HttpResponseMessage>(expected);
        });
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://example.test/");

        var actual = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => invoker.SendAsync(request, source.Token));

        actual.Should().BeSameAs(expected);
    }

    [Fact]
    public async Task SendAsync_WhenInnerHandlerFails_PropagatesTheException()
    {
        var expected = new HttpRequestException("failure");
        using var invoker = CreateInvoker((_, _) => Task.FromException<HttpResponseMessage>(expected));
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://example.test/");

        var actual = await Assert.ThrowsAsync<HttpRequestException>(
            () => invoker.SendAsync(request, TestContext.Current.CancellationToken));

        actual.Should().BeSameAs(expected);
    }

    private static HttpMessageInvoker CreateInvoker(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> callback) =>
        new(new HttpTimeoutHandler { InnerHandler = new CallbackHandler(callback) });

    private static async Task<HttpResponseMessage> WaitForCancellationAsync(HttpRequestMessage request, CancellationToken token)
    {
        await Task.Delay(Timeout.InfiniteTimeSpan, token);
        return new HttpResponseMessage(HttpStatusCode.OK);
    }

    private sealed class CallbackHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> callback) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            callback(request, cancellationToken);
    }
}
