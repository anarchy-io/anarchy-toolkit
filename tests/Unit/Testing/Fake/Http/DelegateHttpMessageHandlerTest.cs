using Anarchy.Toolkit.Testing.Fake.Http;
using AwesomeAssertions;
using System.Net;

namespace Anarchy.Toolkit.Tests.Unit.Testing.Fake.Http;

public sealed class DelegateHttpMessageHandlerTest
{
    [Fact]
    public async Task SendAsync_ForwardsRequestAndCancellationTokenToTheCallback()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://example.test/orders");
        using var cancellationSource = new CancellationTokenSource();
        var cancellationToken = cancellationSource.Token;
        HttpRequestMessage? capturedRequest = null;
        CancellationToken capturedToken = default;
        using var handler = new DelegateHttpMessageHandler((received, token) => {
            capturedRequest = received;
            capturedToken = token;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Accepted));
        });
        using var client = new HttpClient(handler);

        using var response = await client.SendAsync(request, cancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.Accepted);
        capturedRequest.Should().BeSameAs(request);
        capturedToken.CanBeCanceled.Should().BeTrue();
        capturedToken.IsCancellationRequested.Should().BeFalse();
    }

    [Fact]
    public void Send_ForwardsRequestAndCancellationTokenToTheSynchronousCallback()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://example.test/orders");
        using var cancellationSource = new CancellationTokenSource();
        var cancellationToken = cancellationSource.Token;
        HttpRequestMessage? capturedRequest = null;
        CancellationToken capturedToken = default;
        using var handler = DelegateHttpMessageHandler.FromSynchronous((received, token) => {
            capturedRequest = received;
            capturedToken = token;
            return new HttpResponseMessage(HttpStatusCode.Accepted);
        });
        using var client = new HttpClient(handler);

        using var response = client.Send(request, cancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.Accepted);
        capturedRequest.Should().BeSameAs(request);
        capturedToken.CanBeCanceled.Should().BeTrue();
        capturedToken.IsCancellationRequested.Should().BeFalse();
    }
}
