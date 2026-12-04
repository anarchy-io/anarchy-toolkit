using Anarchy.Toolkit.Infrastructure.Http.Configuration;
using Anarchy.Toolkit.Infrastructure.Http.Configuration.Common;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using System.Net;

namespace Anarchy.Toolkit.Tests.Unit.Infrastructure.Http.Configuration.Common;

public class HttpClientConfigurationTest
{
    [Fact]
    public async Task Configure_WhenHandlersAreAddedBeforeAndAfterBase_PreservesRegistrationOrder()
    {
        var events = new List<string>();
        var services = new ServiceCollection();
        var builder = services.AddHttpClient("orders")
            .AddHttpMessageHandler(() => new RecordingHandler("outer", events));
        var configuration = new HttpClientConfiguration<Orders>(new Settings(10000));
        configuration.Configure(builder)
            .AddHttpMessageHandler(() => new RecordingHandler("inner", events))
            .ConfigurePrimaryHttpMessageHandler(() => new CallbackHandler((_, _) => {
                events.Add("transport");
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
            }));
        using var provider = services.BuildServiceProvider();
        using var client = provider.GetRequiredService<IHttpClientFactory>().CreateClient(configuration.GetClientName());

        using var response = await client.GetAsync("orders", TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        events.Should().Equal("outer request", "inner request", "transport", "inner response", "outer response");
        client.BaseAddress.Should().Be(new Uri("https://example.test/"));
        client.Timeout.Should().Be(TimeSpan.FromSeconds(10));
        client.DefaultRequestHeaders.Accept.Should().ContainSingle().Which.MediaType.Should().Be("application/json");
    }

    [Fact]
    public async Task Configure_WhenConfiguredTimeoutExpires_PropagatesTimeoutThroughHttpClient()
    {
        var services = new ServiceCollection();
        var configuration = new HttpClientConfiguration<Orders>(new Settings(50));
        configuration.Configure(services.AddHttpClient(configuration.GetClientName()))
            .ConfigurePrimaryHttpMessageHandler(() => new CallbackHandler(WaitForCancellationAsync));
        using var provider = services.BuildServiceProvider();
        using var client = provider.GetRequiredService<IHttpClientFactory>().CreateClient(configuration.GetClientName());
        using var source = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        source.CancelAfter(TimeSpan.FromSeconds(5));

        var exception = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => client.GetAsync("orders", source.Token));

        source.IsCancellationRequested.Should().BeFalse();
        exception.InnerException.Should().BeOfType<TimeoutException>();
    }

    [Fact]
    public async Task Configure_WhenResponseBodyStalls_ClientTimeoutBoundsBuffering()
    {
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var services = new ServiceCollection();
        var configuration = new HttpClientConfiguration<Orders>(new Settings(500));
        configuration.Configure(services.AddHttpClient(configuration.GetClientName()))
            .ConfigurePrimaryHttpMessageHandler(() => new CallbackHandler((_, _) => Task.FromResult(
                new HttpResponseMessage(HttpStatusCode.OK) { Content = new StalledContent(started) })));
        using var provider = services.BuildServiceProvider();
        using var client = provider.GetRequiredService<IHttpClientFactory>().CreateClient(configuration.GetClientName());
        using var source = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        source.CancelAfter(TimeSpan.FromSeconds(5));

        var exception = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => client.GetAsync("orders", source.Token));

        started.Task.IsCompletedSuccessfully.Should().BeTrue();
        source.IsCancellationRequested.Should().BeFalse();
        exception.InnerException.Should().BeOfType<TimeoutException>();
    }

    [Fact]
    public async Task Configure_WhenCallerCancelsDuringBuffering_PropagatesCallerCancellation()
    {
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var services = new ServiceCollection();
        var configuration = new HttpClientConfiguration<Orders>(new Settings(10000));
        configuration.Configure(services.AddHttpClient(configuration.GetClientName()))
            .ConfigurePrimaryHttpMessageHandler(() => new CallbackHandler((_, _) => Task.FromResult(
                new HttpResponseMessage(HttpStatusCode.OK) { Content = new StalledContent(started) })));
        using var provider = services.BuildServiceProvider();
        using var client = provider.GetRequiredService<IHttpClientFactory>().CreateClient(configuration.GetClientName());
        using var source = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        source.CancelAfter(TimeSpan.FromSeconds(5));

        var pending = client.GetAsync("orders", source.Token);
        await started.Task.WaitAsync(source.Token);
        await source.CancelAsync();

        var exception = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending);
        exception.CancellationToken.Should().Be(source.Token);
    }

    [Fact]
    public async Task Configure_WhenInnerHandlerReportsTimeout_OuterHandlerReceivesGatewayTimeout()
    {
        var events = new List<string>();
        var services = new ServiceCollection();
        var configuration = new HttpClientConfiguration<Orders>(new Settings(10000));
        var builder = services.AddHttpClient(configuration.GetClientName())
            .AddHttpMessageHandler(() => new RecordingHandler("outer", events));
        configuration.Configure(builder)
            .AddHttpMessageHandler(() => new RecordingHandler("inner", events))
            .ConfigurePrimaryHttpMessageHandler(() => new CallbackHandler((_, _) => Task.FromException<HttpResponseMessage>(
                new OperationCanceledException("timeout", new TimeoutException()))));
        using var provider = services.BuildServiceProvider();
        using var client = provider.GetRequiredService<IHttpClientFactory>().CreateClient(configuration.GetClientName());

        using var response = await client.GetAsync("orders", TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.GatewayTimeout);
        events.Should().Equal("outer request", "inner request", "outer response");
    }

    [Fact]
    public async Task Configure_WhenCallerCancels_PropagatesCancellationThroughHttpClient()
    {
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var services = new ServiceCollection();
        var configuration = new HttpClientConfiguration<Orders>(new Settings(10000));
        configuration.Configure(services.AddHttpClient(configuration.GetClientName()))
            .ConfigurePrimaryHttpMessageHandler(() => new CallbackHandler(async (request, token) => {
                started.SetResult();
                return await WaitForCancellationAsync(request, token);
            }));
        using var provider = services.BuildServiceProvider();
        using var client = provider.GetRequiredService<IHttpClientFactory>().CreateClient(configuration.GetClientName());
        using var source = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);

        var pending = client.GetAsync("orders", source.Token);
        await started.Task.WaitAsync(TestContext.Current.CancellationToken);
        await source.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending);
    }

    private static async Task<HttpResponseMessage> WaitForCancellationAsync(HttpRequestMessage request, CancellationToken token)
    {
        await Task.Delay(Timeout.InfiniteTimeSpan, token);
        return new HttpResponseMessage(HttpStatusCode.OK);
    }

    private sealed class Orders;

    private sealed class Settings(int timeout) : IHttpAdapterSettings<Orders>
    {
        public string BaseUrl => "https://example.test/";
        public int DefaultTimeoutMSec => timeout;
        public string ClientName => "orders";
    }

    private sealed class CallbackHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> callback) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            callback(request, cancellationToken);
    }

    private sealed class StalledContent(TaskCompletionSource started) : HttpContent
    {
        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context) =>
            SerializeToStreamAsync(stream, context, CancellationToken.None);

        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context, CancellationToken cancellationToken)
        {
            started.TrySetResult();
            return Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
        }

        protected override bool TryComputeLength(out long length)
        {
            length = 0;
            return false;
        }
    }

    private sealed class RecordingHandler(string name, List<string> events) : DelegatingHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            events.Add($"{name} request");
            var response = await base.SendAsync(request, cancellationToken);
            events.Add($"{name} response");
            return response;
        }
    }
}
