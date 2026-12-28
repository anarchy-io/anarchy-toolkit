using Anarchy.Toolkit.Testing.Fake.Http;
using Anarchy.Toolkit.Testing.MockServer.Client;
using AwesomeAssertions;
using System.Net;

namespace Anarchy.Toolkit.Tests.Unit.Testing.MockServer.Client;

public sealed class MockServerClientTest
{
    [Theory]
    [InlineData(HttpStatusCode.OK)]
    [InlineData(HttpStatusCode.InternalServerError)]
    public async Task ControlCalls_DisposeTheirResponses(HttpStatusCode status)
    {
        var contents = new List<TrackingContent>();
        using var http = new HttpClient(new DelegateHttpMessageHandler((_, _) => {
            contents.Add(new TrackingContent());
            return Task.FromResult(new HttpResponseMessage(status) { Content = contents[^1] });
        }))
        { BaseAddress = new Uri("http://localhost") };
        using var client = new MockServerClient(http);
        var token = TestContext.Current.CancellationToken;
        Func<Task>[] calls =
        [
            () => client.ClearRequestsAsync(token),
            () => client.RemoveExpectationsAsync("id", token),
            () => client.ResetAsync(token),
            () => client.ReloadAsync(token)
        ];

        foreach (var call in calls)
        {
            if (status == HttpStatusCode.OK)
            {
                await call();
            }
            else
            {
                await call.Should().ThrowAsync<HttpRequestException>();
            }
        }

        contents.Should().HaveCount(calls.Length).And.OnlyContain(content => content.IsDisposed);
    }

    private sealed class TrackingContent : ByteArrayContent
    {
        public TrackingContent() : base([])
        {
        }

        public bool IsDisposed { get; private set; }

        protected override void Dispose(bool disposing)
        {
            IsDisposed = true;
            base.Dispose(disposing);
        }
    }
}
