using Anarchy.Toolkit.Core.Events.Extensions.Microsoft.Extensions.DependencyInjection;
using Anarchy.Toolkit.Core.Events.Local;
using Anarchy.Toolkit.Testing.Core.Events.Mock;
using Anarchy.Toolkit.Testing.Extensions.Microsoft.Extensions.DependencyInjection;
using Anarchy.Toolkit.Testing.Telemetry;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moq;

namespace Anarchy.Toolkit.Tests.Unit.Core.Events.Local;

public class LocalEventBusTest
{
    [Fact]
    public async Task PublishAsync_ReportsHandlerFailureThroughTheInjectedTelemetry()
    {
        using var telemetry = new TestTelemetry();
        var failure = new InvalidOperationException("failed");
        var handler = LocalEventHandlerMocker.Mock<ExampleEvent>((_, _) => Task.FromException(failure));
        var services = new ServiceCollection();
        services.AddSingleton(telemetry.Telemetry);
        services.AddSingleton(handler.Object);
        services.AddLocalEventBus();
        using var provider = services.BuildServiceProvider();

        await provider.GetRequiredService<ILocalEventBus>().PublishAsync(new ExampleEvent(), ct: TestContext.Current.CancellationToken);

        telemetry.Logs.Should().ContainSingle().Which.Should().Match<RecordedLog>(log =>
            log.Level == LogLevel.Error && log.Exception == failure
            && log.Message.Contains($"[{nameof(LocalEventBus)} → ") && log.Message.Contains("Failed to process in-memory event"));
    }

    [Fact]
    public async Task PublishAsync_ReportsHandlerFailureToTheRegisteredLoggingProvider()
    {
        using var telemetry = new TestTelemetry();
        var handler = LocalEventHandlerMocker.Mock<ExampleEvent>((_, _) =>
            Task.FromException(new InvalidOperationException("failed")));
        var services = new ServiceCollection();
        services.AddTestTelemetry(telemetry);
        services.AddSingleton(handler.Object);
        services.AddLocalEventBus();
        using var provider = services.BuildServiceProvider();

        await provider.GetRequiredService<ILocalEventBus>().PublishAsync(new ExampleEvent(), ct: TestContext.Current.CancellationToken);

        telemetry.Logs.Should().ContainSingle().Which.Message.Should().Contain("Failed to process in-memory event");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task PublishAsync_WhenHandlerThrowsForCallerCancellation_RespectsAbsorbErrors(bool absorbErrors)
    {
        using var telemetry = new TestTelemetry();
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();
        var cancellationException = new OperationCanceledException(cancellation.Token);
        var canceledHandler = LocalEventHandlerMocker.Mock<ExampleEvent>((_, _) => Task.FromException(cancellationException));
        var remainingHandler = LocalEventHandlerMocker.Mock<ExampleEvent>();
        var services = new ServiceCollection();
        services.AddSingleton(telemetry.Telemetry);
        services.AddSingleton(canceledHandler.Object);
        services.AddSingleton(remainingHandler.Object);
        services.AddLocalEventBus();
        using var provider = services.BuildServiceProvider();

        var bus = provider.GetRequiredService<ILocalEventBus>();
        if (absorbErrors)
        {
            await bus.PublishAsync(new ExampleEvent(), ct: cancellation.Token);
        }
        else
        {
            var act = () => bus.PublishAsync(new ExampleEvent(), absorbErrors: false, ct: cancellation.Token);
            (await act.Should().ThrowAsync<OperationCanceledException>()).Which.Should().BeSameAs(cancellationException);
        }

        remainingHandler.Verify(
            handler => handler.HandleAsync(It.IsAny<ExampleEvent>(), cancellation.Token),
            absorbErrors ? Times.Once() : Times.Never());
        telemetry.Logs.Should().ContainSingle().Which.Exception.Should().BeSameAs(cancellationException);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task PublishWithCallerCancellationAsync_WhenCallerCancels_StopsWithoutLogging(bool absorbErrors)
    {
        using var telemetry = new TestTelemetry();
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();
        var failure = new OperationCanceledException(cancellation.Token);
        var canceled = LocalEventHandlerMocker.Mock<ExampleEvent>((_, _) => Task.FromException(failure));
        var remaining = LocalEventHandlerMocker.Mock<ExampleEvent>();
        using var provider = new ServiceCollection().AddSingleton(canceled.Object).AddSingleton(remaining.Object)
            .BuildServiceProvider();
        var bus = new LocalEventBus(provider, telemetry.Telemetry);

        var act = () => bus.PublishWithCallerCancellationAsync(new ExampleEvent(), absorbErrors, cancellation.Token);

        (await act.Should().ThrowAsync<OperationCanceledException>()).Which.Should().BeSameAs(failure);
        canceled.Verify(handler => handler.HandleAsync(It.IsAny<ExampleEvent>(), cancellation.Token), Times.Once);
        remaining.Verify(handler => handler.HandleAsync(It.IsAny<ExampleEvent>(), It.IsAny<CancellationToken?>()), Times.Never);
        telemetry.Logs.Should().BeEmpty();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PublishAsync_WhenHandlerThrowsUnrelatedCancellation_AbsorbsFailureAndRunsRemainingHandlers(bool optIn)
    {
        using var telemetry = new TestTelemetry();
        var unrelatedCancellation = new OperationCanceledException("handler canceled independently");
        var canceledHandler = LocalEventHandlerMocker.Mock<ExampleEvent>((_, _) => Task.FromException(unrelatedCancellation));
        var remainingHandler = LocalEventHandlerMocker.Mock<ExampleEvent>();
        var services = new ServiceCollection();
        services.AddSingleton(telemetry.Telemetry);
        services.AddSingleton(canceledHandler.Object);
        services.AddSingleton(remainingHandler.Object);
        services.AddLocalEventBus();
        using var provider = services.BuildServiceProvider();

        var bus = (LocalEventBus)provider.GetRequiredService<ILocalEventBus>();
        if (optIn)
        {
            await bus.PublishWithCallerCancellationAsync(new ExampleEvent(), cancellationToken: TestContext.Current.CancellationToken);
        }
        else
        {
            await bus.PublishAsync(new ExampleEvent(), cancellationToken: TestContext.Current.CancellationToken);
        }

        remainingHandler.Verify(
            handler => handler.HandleAsync(It.IsAny<ExampleEvent>(), It.IsAny<CancellationToken?>()),
            Times.Once);
        telemetry.Logs.Should().ContainSingle().Which.Exception.Should().BeSameAs(unrelatedCancellation);
    }

    public sealed class ExampleEvent : ILocalEvent;
}
