using Anarchy.Toolkit.Infrastructure.CorrelationId.Core.Entity;
using Anarchy.Toolkit.Infrastructure.CorrelationId.Core.Service;
using Anarchy.Toolkit.Infrastructure.CorrelationId.Core.ValueSet;
using Anarchy.Toolkit.Infrastructure.CorrelationId.Service.Http.Handler;
using AwesomeAssertions;
using System.Net;

namespace Anarchy.Toolkit.Tests.Unit.Infrastructure.CorrelationId.Service.Http.Handler;

public class CorrelationIdHandlerTest
{
    [Fact]
    public async Task SendAsync_WithConfiguredNames_ForwardsAmbientValuesWithoutChangingContext()
    {
        var options = new CorrelationIdOptions
        {
            CorrelationIdHeaderName = "X-Request-Id",
            AttemptIdHeaderName = "X-Request-Attempt"
        };
        var terminal = new RecordingHandler();
        using var invoker = new HttpMessageInvoker(new CorrelationIdHandler(options) { InnerHandler = terminal });
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://example.test/");
        CorrelationContext.SetCorrelationValues("correlation", "attempt");

        try
        {
            using var response = await invoker.SendAsync(request, TestContext.Current.CancellationToken);

            terminal.Sends.Should().ContainSingle();
            terminal.Sends[0].Should().ContainKey("X-Request-Id").WhoseValue.Should().Be("correlation");
            terminal.Sends[0].Should().ContainKey("X-Request-Attempt").WhoseValue.Should().Be("attempt");
            CorrelationContext.CorrelationId.Should().Be("correlation");
            CorrelationContext.AttemptId.Should().Be("attempt");
            request.Headers.Contains("X-Request-Id").Should().BeFalse();
            request.Headers.Contains("X-Request-Attempt").Should().BeFalse();
        }
        finally
        {
            CorrelationContext.SetCorrelationValues(null, null);
        }
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("", " ")]
    public async Task SendAsync_WithoutAmbientValues_DoesNotAddHeaders(string? correlationId, string? attemptId)
    {
        var terminal = new RecordingHandler();
        var options = new CorrelationIdOptions { OutgoingAttemptId = OutgoingAttemptIdBehavior.Forward };
        using var invoker = new HttpMessageInvoker(new CorrelationIdHandler(options) { InnerHandler = terminal });
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://example.test/");
        CorrelationContext.SetCorrelationValues(correlationId, attemptId);

        try
        {
            using var response = await invoker.SendAsync(request, TestContext.Current.CancellationToken);

            terminal.Sends[0].Should().NotContainKey(CorrelationHeaderNames.CorrelationId)
                .And.NotContainKey(CorrelationHeaderNames.AttemptId);
        }
        finally
        {
            CorrelationContext.SetCorrelationValues(null, null);
        }
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("", " ")]
    public async Task SendAsync_NewPerCallWithoutAmbientValues_GeneratesNewAttemptPerRetryWithoutLeakingState(
        string? correlationId, string? attemptId)
    {
        var terminal = new RecordingHandler();
        var correlation = new CorrelationIdHandler(new CorrelationIdOptions
        {
            OutgoingAttemptId = OutgoingAttemptIdBehavior.NewPerCall
        })
        { InnerHandler = terminal };
        using var invoker = new HttpMessageInvoker(new RetryHandler { InnerHandler = correlation });
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://example.test/");
        CorrelationContext.SetCorrelationValues(correlationId, attemptId);

        try
        {
            using var response = await invoker.SendAsync(request, TestContext.Current.CancellationToken);

            terminal.Sends.Should().HaveCount(2);
            terminal.Sends[0].Should().NotContainKey(CorrelationHeaderNames.CorrelationId);
            terminal.Sends[1].Should().NotContainKey(CorrelationHeaderNames.CorrelationId);
            var firstAttempt = terminal.Sends[0][CorrelationHeaderNames.AttemptId];
            var secondAttempt = terminal.Sends[1][CorrelationHeaderNames.AttemptId];
            Guid.TryParse(firstAttempt, out var firstId).Should().BeTrue();
            Guid.TryParse(secondAttempt, out var secondId).Should().BeTrue();
            firstId.Should().NotBe(Guid.Empty);
            secondId.Should().NotBe(Guid.Empty).And.NotBe(firstId);
            request.Headers.Contains(CorrelationHeaderNames.CorrelationId).Should().BeFalse();
            request.Headers.Contains(CorrelationHeaderNames.AttemptId).Should().BeFalse();
            CorrelationContext.CorrelationId.Should().Be(correlationId);
            CorrelationContext.AttemptId.Should().Be(attemptId);
        }
        finally
        {
            CorrelationContext.SetCorrelationValues(null, null);
        }
    }

    [Theory]
    [InlineData("correlation", null)]
    [InlineData(null, "attempt")]
    public async Task SendAsync_WithOneAmbientValue_ForwardsOnlyThatValue(string? correlationId, string? attemptId)
    {
        var terminal = new RecordingHandler();
        using var invoker = new HttpMessageInvoker(new CorrelationIdHandler(new CorrelationIdOptions())
        {
            InnerHandler = terminal
        });
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://example.test/");
        CorrelationContext.SetCorrelationValues(correlationId, attemptId);

        try
        {
            using var response = await invoker.SendAsync(request, TestContext.Current.CancellationToken);

            terminal.Sends[0].ContainsKey(CorrelationHeaderNames.CorrelationId).Should().Be(correlationId is not null);
            terminal.Sends[0].ContainsKey(CorrelationHeaderNames.AttemptId).Should().Be(attemptId is not null);
        }
        finally
        {
            CorrelationContext.SetCorrelationValues(null, null);
        }
    }

    [Fact]
    public async Task SendAsync_NewPerCallWithCorrelationOnly_GeneratesAttemptId()
    {
        var terminal = new RecordingHandler();
        using var invoker = new HttpMessageInvoker(new CorrelationIdHandler(new CorrelationIdOptions
        {
            OutgoingAttemptId = OutgoingAttemptIdBehavior.NewPerCall
        })
        { InnerHandler = terminal });
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://example.test/");
        CorrelationContext.SetCorrelationValues("correlation", null);

        try
        {
            using var response = await invoker.SendAsync(request, TestContext.Current.CancellationToken);

            Guid.TryParse(terminal.Sends[0][CorrelationHeaderNames.AttemptId], out var attemptId).Should().BeTrue();
            attemptId.Should().NotBe(Guid.Empty);
            CorrelationContext.AttemptId.Should().BeNull();
        }
        finally
        {
            CorrelationContext.SetCorrelationValues(null, null);
        }
    }

    [Fact]
    public async Task SendAsync_WithExistingHeaders_PreservesCallerValues()
    {
        var terminal = new RecordingHandler();
        var options = new CorrelationIdOptions { OutgoingAttemptId = OutgoingAttemptIdBehavior.NewPerCall };
        using var invoker = new HttpMessageInvoker(new CorrelationIdHandler(options) { InnerHandler = terminal });
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://example.test/");
        request.Headers.Add(CorrelationHeaderNames.CorrelationId, "explicit-correlation");
        request.Headers.Add(CorrelationHeaderNames.AttemptId, "explicit-attempt");
        CorrelationContext.SetCorrelationValues("ambient-correlation", "ambient-attempt");

        try
        {
            using var response = await invoker.SendAsync(request, TestContext.Current.CancellationToken);

            terminal.Sends[0][CorrelationHeaderNames.CorrelationId].Should().Be("explicit-correlation");
            terminal.Sends[0][CorrelationHeaderNames.AttemptId].Should().Be("explicit-attempt");
            request.Headers.GetValues(CorrelationHeaderNames.AttemptId).Single().Should().Be("explicit-attempt");
        }
        finally
        {
            CorrelationContext.SetCorrelationValues(null, null);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SendAsync_WithRetry_GeneratesAttemptAccordingToHandlerPlacement(bool correlationInsideRetry)
    {
        var terminal = new RecordingHandler();
        var correlation = new CorrelationIdHandler(new CorrelationIdOptions
        {
            OutgoingAttemptId = OutgoingAttemptIdBehavior.NewPerCall
        });
        var retry = new RetryHandler();
        DelegatingHandler first;
        if (correlationInsideRetry)
        {
            retry.InnerHandler = correlation;
            correlation.InnerHandler = terminal;
            first = retry;
        }
        else
        {
            correlation.InnerHandler = retry;
            retry.InnerHandler = terminal;
            first = correlation;
        }

        using var invoker = new HttpMessageInvoker(first);
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://example.test/");
        CorrelationContext.SetCorrelationValues("correlation", "ambient-attempt");

        try
        {
            using var response = await invoker.SendAsync(request, TestContext.Current.CancellationToken);

            terminal.Sends.Should().HaveCount(2);
            terminal.Sends.Select(send => send[CorrelationHeaderNames.CorrelationId])
                .Should().Equal("correlation", "correlation");
            var firstAttempt = terminal.Sends[0][CorrelationHeaderNames.AttemptId];
            var secondAttempt = terminal.Sends[1][CorrelationHeaderNames.AttemptId];
            Guid.TryParse(firstAttempt, out var firstId).Should().BeTrue();
            firstId.Should().NotBe(Guid.Empty);
            Guid.TryParse(secondAttempt, out var secondId).Should().BeTrue();
            secondId.Should().NotBe(Guid.Empty);
            (firstAttempt != secondAttempt).Should().Be(correlationInsideRetry);
            CorrelationContext.AttemptId.Should().Be("ambient-attempt");
        }
        finally
        {
            CorrelationContext.SetCorrelationValues(null, null);
        }
    }

    [Fact]
    public async Task SendAsync_WithForwardAndRetry_ReusesAmbientAttemptId()
    {
        var terminal = new RecordingHandler();
        var correlation = new CorrelationIdHandler(new CorrelationIdOptions()) { InnerHandler = terminal };
        using var invoker = new HttpMessageInvoker(new RetryHandler { InnerHandler = correlation });
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://example.test/");
        CorrelationContext.SetCorrelationValues("correlation", "ambient-attempt");

        try
        {
            using var response = await invoker.SendAsync(request, TestContext.Current.CancellationToken);

            terminal.Sends.Select(send => send[CorrelationHeaderNames.AttemptId])
                .Should().Equal("ambient-attempt", "ambient-attempt");
        }
        finally
        {
            CorrelationContext.SetCorrelationValues(null, null);
        }
    }

    [Fact]
    public async Task SendAsync_WhenInnerHandlerFails_RemovesAddedHeaders()
    {
        var terminal = new FailingHandler();
        using var invoker = new HttpMessageInvoker(new CorrelationIdHandler(new CorrelationIdOptions())
        {
            InnerHandler = terminal
        });
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://example.test/");
        CorrelationContext.SetCorrelationValues("correlation", "attempt");

        try
        {
            await invoker.Invoking(x => x.SendAsync(request, TestContext.Current.CancellationToken))
                .Should().ThrowAsync<InvalidOperationException>();
            request.Headers.Contains(CorrelationHeaderNames.CorrelationId).Should().BeFalse();
            request.Headers.Contains(CorrelationHeaderNames.AttemptId).Should().BeFalse();
        }
        finally
        {
            CorrelationContext.SetCorrelationValues(null, null);
        }
    }

    private sealed class RecordingHandler : HttpMessageHandler
    {
        public List<Dictionary<string, string>> Sends { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Sends.Add(request.Headers.ToDictionary(header => header.Key, header => string.Join(",", header.Value),
                StringComparer.OrdinalIgnoreCase));
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
        }
    }

    private sealed class RetryHandler : DelegatingHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            using var first = await base.SendAsync(request, cancellationToken);
            return await base.SendAsync(request, cancellationToken);
        }
    }

    private sealed class FailingHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            throw new InvalidOperationException("send failed");
        }
    }
}
