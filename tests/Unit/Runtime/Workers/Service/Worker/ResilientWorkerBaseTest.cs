using Anarchy.Toolkit.Core.Telemetry;
using Anarchy.Toolkit.Core.Telemetry.Extensions.System;
using Anarchy.Toolkit.Infrastructure.CorrelationId.Core.Entity;
using Anarchy.Toolkit.Infrastructure.CorrelationId.Core.Service;
using Anarchy.Toolkit.Infrastructure.CorrelationId.Extensions.Microsoft.Extensions.DependencyInjection;
using Anarchy.Toolkit.Runtime.Workers.Service.Worker;
using Anarchy.Toolkit.Testing.Telemetry;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using System.Net;

namespace Anarchy.Toolkit.Tests.Unit.Runtime.Workers.Service.Worker;

public sealed class ResilientWorkerBaseTest : IDisposable
{
    private const double IntervalInSeconds = 0.01; // 10 ms — kept tiny so the loop iterates quickly
    private readonly TestTelemetry _telemetry = new();

    private ResilientWorkerFixture CreateSut(ResilientWorkerFixture.PerformWorkResult result,
                                             CorrelationIdOptions? options = null) =>
        new(result, _telemetry.Telemetry, IntervalInSeconds, IntervalInSeconds, options);

    public void Dispose() => _telemetry.Dispose();

    [Fact]
    public void Constructor_WithServiceProvider_ResolvesRegisteredCorrelationIdOptions()
    {
        var options = new CorrelationIdOptions { CorrelationIdPropertyName = "trace.correlation" };
        using var provider = new ServiceCollection().AddSingleton(options).BuildServiceProvider();

        var sut = new ProviderFixture(_telemetry.Telemetry, provider);

        Assert.Same(options, sut.OptionsRegisteredInProvider);
    }

    [Fact]
    public void Constructor_WithServiceProviderAndNoRegistration_FallsBackToDefaults()
    {
        using var provider = new ServiceCollection().BuildServiceProvider();

        var sut = new ProviderFixture(_telemetry.Telemetry, provider);

        Assert.Equal(new CorrelationIdOptions().CorrelationIdPropertyName, sut.OptionsRegisteredInProvider.CorrelationIdPropertyName);
    }

    [Fact]
    public void Constructor_WithExplicitCorrelationIdOptions_PrefersExplicitOptions()
    {
        var registered = new CorrelationIdOptions { CorrelationIdPropertyName = "registered" };
        var explicitOptions = new CorrelationIdOptions { CorrelationIdPropertyName = "explicit" };
        using var provider = new ServiceCollection().AddSingleton(registered).BuildServiceProvider();

        var sut = new ProviderFixture(_telemetry.Telemetry, provider, explicitOptions);

        Assert.Same(explicitOptions, sut.OptionsRegisteredInProvider);
    }

    [Fact(Timeout = 5000)]
    public async Task ExecuteAsync_WhenPerformWorkReturnsTrue_LoopsMultipleTimes()
    {
        var sut = CreateSut(ResilientWorkerFixture.PerformWorkResult.True);

        await sut.StartAsync(TestContext.Current.CancellationToken);
        await WaitUntilAsync(() => sut.PerformWorkCallCount >= 3);
        await sut.StopAsync(TestContext.Current.CancellationToken);

        Assert.True(sut.Finished);
        Assert.True(sut.PerformWorkCallCount >= 3);
    }

    [Fact(Timeout = 5000)]
    public async Task ExecuteAsync_WhenPerformWorkReturnsFalse_LoopsMultipleTimes()
    {
        var sut = CreateSut(ResilientWorkerFixture.PerformWorkResult.False);

        await sut.StartAsync(TestContext.Current.CancellationToken);
        await WaitUntilAsync(() => sut.PerformWorkCallCount >= 3);
        await sut.StopAsync(TestContext.Current.CancellationToken);

        Assert.True(sut.Finished);
        Assert.True(sut.PerformWorkCallCount >= 3);
    }

    [Fact(Timeout = 5000)]
    public async Task ExecuteAsync_WhenPerformWorkThrows_RetriesMultipleTimes()
    {
        var sut = CreateSut(ResilientWorkerFixture.PerformWorkResult.Exception);

        await sut.StartAsync(TestContext.Current.CancellationToken);
        await WaitUntilAsync(() => sut.PerformWorkCallCount >= 3, timeoutMs: 2000);
        await sut.StopAsync(TestContext.Current.CancellationToken);

        Assert.True(sut.Finished);
        Assert.True(sut.PerformWorkCallCount >= 3);
        _telemetry.Logs.Should().Contain(log => log.Message.Contains("Worker action failed; retrying"));
    }

    [Fact(Timeout = 5000)]
    public async Task ExecuteAsync_GivesEachIterationACorrelationIdAndEachAttemptAnAttemptId()
    {
        var sut = CreateSut(ResilientWorkerFixture.PerformWorkResult.FailsOnceThenTrue);

        await sut.StartAsync(TestContext.Current.CancellationToken);
        await WaitUntilAsync(() => sut.Attempts.Count >= 3);
        await sut.StopAsync(TestContext.Current.CancellationToken);

        var attempts = sut.Attempts.ToArray();
        attempts.Should().AllSatisfy(attempt => {
            attempt.CorrelationId.Should().NotBeNullOrEmpty();
            attempt.AttemptId.Should().NotBeNullOrEmpty();
        });
        attempts[0].CorrelationId.Should().Be(attempts[1].CorrelationId, "a retry belongs to the same iteration");
        attempts[0].AttemptId.Should().NotBe(attempts[1].AttemptId, "each attempt gets its own id");
        attempts[2].CorrelationId.Should().NotBe(attempts[1].CorrelationId, "the next iteration gets a new id");
        _telemetry.Logs.Should().Contain(log => log.Message.Contains("Working")
                                                && Equals(log.Scopes.GetValueOrDefault("CorrelationId"), attempts[0].CorrelationId)
                                                && Equals(log.Scopes.GetValueOrDefault("AttemptId"), attempts[0].AttemptId),
            "the ids reach the logging scope");
        _telemetry.Logs.Should().Contain(log => log.Message.Contains("Worker action failed; retrying")
                                                && Equals(log.Scopes.GetValueOrDefault("CorrelationId"), attempts[0].CorrelationId));
        CorrelationContext.CorrelationId.Should().BeNull("the scope is restored once the iteration ends");
    }

    [Fact(Timeout = 5000)]
    public async Task ExecuteAsync_UsesTheConfiguredCorrelationPropertyNames()
    {
        var options = new CorrelationIdOptions { CorrelationIdPropertyName = "trace.correlation", AttemptIdPropertyName = "trace.attempt" };
        var sut = CreateSut(ResilientWorkerFixture.PerformWorkResult.True, options);

        await sut.StartAsync(TestContext.Current.CancellationToken);
        await WaitUntilAsync(() => sut.Attempts.Count >= 1);
        await sut.StopAsync(TestContext.Current.CancellationToken);

        _telemetry.Logs.Should().Contain(log => log.Message.Contains("Working")
                                                && log.Scopes.ContainsKey("trace.correlation")
                                                && log.Scopes.ContainsKey("trace.attempt"));
    }

    [Fact(Timeout = 5000)]
    public async Task ExecuteAsync_WhenResolvedFromDI_UsesRegisteredNamesInLogScopeAndOutgoingHttp()
    {
        var options = new CorrelationIdOptions
        {
            CorrelationIdHeaderName = "X-Worker-Correlation",
            AttemptIdHeaderName = "X-Worker-Attempt",
            CorrelationIdPropertyName = "worker.correlation",
            AttemptIdPropertyName = "worker.attempt"
        };
        var handler = new CapturingHandler();
        var completed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var services = new ServiceCollection();
        services.AddSingleton(_telemetry.Telemetry);
        services.AddCorrelationId(options);
        services.AddHttpClient("correlated")
            .ConfigurePrimaryHttpMessageHandler(() => handler)
            .AddCorrelationId();
        services.AddSingleton<ProviderHttpFixture>(provider => new ProviderHttpFixture(
            _telemetry.Telemetry, provider, provider.GetRequiredService<IHttpClientFactory>(), completed));
        using var provider = services.BuildServiceProvider();
        var sut = provider.GetRequiredService<ProviderHttpFixture>();

        await sut.StartAsync(TestContext.Current.CancellationToken);
        try
        {
            await completed.Task.WaitAsync(TestContext.Current.CancellationToken);
        }
        finally
        {
            await sut.StopAsync(CancellationToken.None);
        }

        Assert.NotNull(handler.CorrelationId);
        Assert.NotNull(handler.AttemptId);
        Assert.Contains(_telemetry.Logs, log => log.Message.Contains("Working")
                                                && Equals(log.Scopes.GetValueOrDefault("worker.correlation"), handler.CorrelationId)
                                                && Equals(log.Scopes.GetValueOrDefault("worker.attempt"), handler.AttemptId));
    }

    [Fact(Timeout = 5000)]
    public async Task ExecuteAsync_WhenCancellationRequestedDuringWork_ExitsGracefullyWithoutRetrying()
    {
        var sut = CreateSut(ResilientWorkerFixture.PerformWorkResult.BlocksUntilCancelled);

        await sut.StartAsync(TestContext.Current.CancellationToken);
        await WaitUntilAsync(() => sut.PerformWorkCallCount >= 1);
        await sut.StopAsync(TestContext.Current.CancellationToken);

        Assert.True(sut.Finished);
        Assert.Equal(1, sut.PerformWorkCallCount); // token cancelled mid-work, no retry
    }

    [Theory(Timeout = 5000)]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ExecuteAsync_WhenWorkThrowsUnrelatedCancellation_StopsWithoutRetrying(bool optIn)
    {
        var sut = CreateSut(ResilientWorkerFixture.PerformWorkResult.UnrelatedCancellation);
        sut.OptIn = optIn;

        await sut.StartAsync(TestContext.Current.CancellationToken);
        await WaitUntilAsync(() => sut.Finished);
        await sut.StopAsync(TestContext.Current.CancellationToken);

        Assert.Equal(1, sut.PerformWorkCallCount);
        var expected = optIn ? "Worker failed" : "gracefully stopped";
        _telemetry.Logs.Should().Contain(log => log.Message.Contains(expected));
    }

    private static async Task WaitUntilAsync(Func<bool> predicate, int timeoutMs = 1000)
    {
        var timeoutAt = DateTime.UtcNow.AddMilliseconds(timeoutMs);
        while (DateTime.UtcNow < timeoutAt)
        {
            if (predicate())
            {
                return;
            }

            await Task.Delay(2, TestContext.Current.CancellationToken);
        }

        throw new TimeoutException("Condition was not reached before timeout");
    }

    private class ResilientWorkerFixture(
        ResilientWorkerFixture.PerformWorkResult resultPerformWork,
        AppTelemetry telemetry,
        double recurringIntervalInSeconds,
        double delayedIntervalInSeconds,
        CorrelationIdOptions? correlationIdOptions)
        : ResilientWorkerBase(telemetry, recurringIntervalInSeconds, delayedIntervalInSeconds,
            correlationIdOptions: correlationIdOptions)
    {
        private int _performWorkCallCount;

        public bool OptIn { get; set; }

        protected override bool TreatUnexpectedCancellationAsFailure => OptIn || base.TreatUnexpectedCancellationAsFailure;

        public int PerformWorkCallCount => _performWorkCallCount;

        public System.Collections.Concurrent.ConcurrentQueue<(string? CorrelationId, string? AttemptId)> Attempts { get; } = new();

        public enum PerformWorkResult
        {
            True,
            False,
            Exception,
            BlocksUntilCancelled,
            FailsOnceThenTrue,
            UnrelatedCancellation
        }

        protected override async Task<bool> PerformWorkAsync(CancellationToken token)
        {
            var call = Interlocked.Increment(ref _performWorkCallCount);
            Telemetry.LogInformation(this.CalledFrom(), "Working");
            Attempts.Enqueue((CorrelationContext.CorrelationId, CorrelationContext.AttemptId));

            if (resultPerformWork == PerformWorkResult.BlocksUntilCancelled)
            {
                await Task.Delay(int.MaxValue, token); // blocks until token is cancelled
                return false;
            }

            return resultPerformWork switch
            {
                PerformWorkResult.True => true,
                PerformWorkResult.False => false,
                PerformWorkResult.Exception => throw new Exception("Mocked behavior"),
                PerformWorkResult.FailsOnceThenTrue when call % 2 == 1 => throw new Exception("Transient"),
                PerformWorkResult.FailsOnceThenTrue => true,
                PerformWorkResult.UnrelatedCancellation => throw new OperationCanceledException("Unrelated"),
                _ => throw new InvalidOperationException($"Unexpected {resultPerformWork}.")
            };
        }
    }

    private sealed class ProviderFixture(AppTelemetry telemetry, IServiceProvider serviceProvider,
        CorrelationIdOptions? correlationIdOptions = null)
        : ResilientWorkerBase(telemetry, serviceProvider,
            correlationIdOptions: correlationIdOptions)
    {
        public CorrelationIdOptions OptionsRegisteredInProvider => CorrelationIdOptions;

        protected override Task<bool> PerformWorkAsync(CancellationToken token) => Task.FromResult(false);
    }

    private sealed class ProviderHttpFixture(AppTelemetry telemetry, IServiceProvider serviceProvider,
        IHttpClientFactory clients, TaskCompletionSource completed)
        : ResilientWorkerBase(telemetry, serviceProvider, recurringIntervalInSeconds: 30, delayedIntervalInSeconds: 30)
    {
        protected override async Task<bool> PerformWorkAsync(CancellationToken token)
        {
            Telemetry.LogInformation(this.CalledFrom(), "Working");
            using var client = clients.CreateClient("correlated");
            using var response = await client.GetAsync("https://example.test/", token);
            response.EnsureSuccessStatusCode();
            completed.TrySetResult();
            return false;
        }
    }

    private sealed class CapturingHandler : HttpMessageHandler
    {
        public string? CorrelationId { get; private set; }
        public string? AttemptId { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            CorrelationId = request.Headers.GetValues("X-Worker-Correlation").Single();
            AttemptId = request.Headers.GetValues("X-Worker-Attempt").Single();
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
        }
    }
}
