using Anarchy.Toolkit.Infrastructure.CorrelationId.Core.Entity;
using Anarchy.Toolkit.Infrastructure.CorrelationId.Core.Service;
using Anarchy.Toolkit.Infrastructure.CorrelationId.Extensions.Microsoft.Extensions.DependencyInjection;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using System.Net;

namespace Anarchy.Toolkit.Tests.Unit.Infrastructure.CorrelationId.Extensions.Microsoft.Extensions.DependencyInjection;

public class CorrelationIdHttpClientBuilderExtensionsTest
{
    [Fact]
    public async Task AddCorrelationId_UsesRegisteredOptionsAndPropagatesHeaders()
    {
        var services = new ServiceCollection();
        var options = new CorrelationIdOptions
        {
            CorrelationIdHeaderName = "X-Custom-Correlation",
            AttemptIdHeaderName = "X-Custom-Attempt"
        };
        services.AddCorrelationId(options);
        var terminal = new CapturingHandler();
        var builder = services.AddHttpClient("correlated")
            .ConfigurePrimaryHttpMessageHandler(() => terminal);
        builder.AddCorrelationId().Should().BeSameAs(builder);
        using var provider = services.BuildServiceProvider();
        using var client = provider.GetRequiredService<IHttpClientFactory>().CreateClient("correlated");
        CorrelationContext.SetCorrelationValues("correlation", "attempt");

        try
        {
            using var response = await client.GetAsync("https://example.test/", TestContext.Current.CancellationToken);

            terminal.CorrelationId.Should().Be("correlation");
            terminal.AttemptId.Should().Be("attempt");
            provider.GetRequiredService<CorrelationIdOptions>().Should().BeSameAs(options);
        }
        finally
        {
            CorrelationContext.SetCorrelationValues(null, null);
        }
    }

    [Fact]
    public void AddCorrelationId_WithoutOptions_RegistersDefaults()
    {
        var services = new ServiceCollection();
        services.AddHttpClient("correlated").AddCorrelationId();
        using var provider = services.BuildServiceProvider();

        provider.GetRequiredService<CorrelationIdOptions>().OutgoingAttemptId
            .Should().Be(OutgoingAttemptIdBehavior.Forward);
        using var client = provider.GetRequiredService<IHttpClientFactory>().CreateClient("correlated");
    }

    private sealed class CapturingHandler : HttpMessageHandler
    {
        public string? CorrelationId { get; private set; }
        public string? AttemptId { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            CorrelationId = request.Headers.GetValues("X-Custom-Correlation").Single();
            AttemptId = request.Headers.GetValues("X-Custom-Attempt").Single();
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
        }
    }
}
