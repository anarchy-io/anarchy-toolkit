using Anarchy.Toolkit.Core.Events.Domain;
using Anarchy.Toolkit.Core.Events.Domain.Exceptions;
using Anarchy.Toolkit.Core.Events.Envelopes;
using Anarchy.Toolkit.Testing;
using Anarchy.Toolkit.Testing.Core.Events.Mock;
using Anarchy.Toolkit.Tests.Unit.Core.Events.Dummy;
using Anarchy.Toolkit.Tests.Unit.Core.Events.Fixture;
using AwesomeAssertions;
using Moq;
using System.Collections.Immutable;

namespace Anarchy.Toolkit.Tests.Unit.Core.Events.Domain;

public class DomainEventHandlerDispatcherTest : TestCaseBase
{
    private readonly Mock<IDomainEventHandler<DummyStateEntity>> _mockEventHandlerCanHandle;
    private readonly Mock<IDomainEventHandler<DummyStateEntity>> _mockEventHandlerCannotHandle;
    private readonly DomainEventHandlerDispatcher<DummyStateEntity> _sut;

    private readonly DummyStateEntity _fixtureGenericDomainModel = new DummyStateEntityFixture().Build();

    public DomainEventHandlerDispatcherTest()
    {
        _mockEventHandlerCannotHandle = DomainEventHandlerMocker.Mock<DummyStateEntity>(false);
        _mockEventHandlerCanHandle = DomainEventHandlerMocker.Mock<DummyStateEntity>(canHandle: true,
            handleAsync: (_, _, _) => Task.FromResult(_fixtureGenericDomainModel));

        _sut = new DomainEventHandlerDispatcher<DummyStateEntity>(ImmutableList.Create(_mockEventHandlerCanHandle.Object,
            _mockEventHandlerCannotHandle.Object));
    }

    [Fact]
    public async Task ProcessAsync_WhenItIsNotValid_ShouldSkipHandler()
    {
        // Act
        await _sut.ProcessAsync(DummyDomainEventEnvelopeFixture.CreateForReadyOrder(), _fixtureGenericDomainModel);

        // Assert
        _mockEventHandlerCanHandle.Verify(
            x => x.HandleAsync(It.IsAny<DomainEventEnvelope>(), It.IsAny<DummyStateEntity?>(), It.IsAny<CancellationToken?>()),
            Times.Once);

        _mockEventHandlerCannotHandle.Verify(
            x => x.HandleAsync(It.IsAny<DomainEventEnvelope>(), It.IsAny<DummyStateEntity?>(), It.IsAny<CancellationToken?>()),
            Times.Never);
    }

    [Fact]
    public async Task ProcessAsync_WhenHandlerCheckFails_ShouldThrowException()
    {
        // Arrange
        _mockEventHandlerCanHandle.Setup(x =>
                x.CanHandleEvent(It.IsAny<DomainEventEnvelope>(), It.IsAny<DummyStateEntity?>()))
            .Throws(new Exception());

        var act = async () => await _sut.ProcessAsync(DummyDomainEventEnvelopeFixture.CreateForReadyOrder(),
            _fixtureGenericDomainModel);

        // Act & Assert
        await act.Should().ThrowAsync<UnableToHandleEventException>();

        _mockEventHandlerCanHandle.Verify(
            x => x.CanHandleEvent(It.IsAny<DomainEventEnvelope>(), It.IsAny<DummyStateEntity?>()),
            Times.Once);

        _mockEventHandlerCanHandle.Verify(
            x => x.HandleAsync(It.IsAny<DomainEventEnvelope>(), It.IsAny<DummyStateEntity?>(), It.IsAny<CancellationToken?>()),
            Times.Never);
    }

    [Fact]
    public async Task ProcessAsync_WhenHandlerProcessFails_ShouldThrowException()
    {
        // Arrange
        _mockEventHandlerCanHandle.Setup(x =>
                x.HandleAsync(It.IsAny<DomainEventEnvelope>(), It.IsAny<DummyStateEntity?>(), It.IsAny<CancellationToken?>()))
            .Throws(new Exception());

        var act = async () => await _sut.ProcessAsync(DummyDomainEventEnvelopeFixture.CreateForReadyOrder(),
            _fixtureGenericDomainModel);

        // Act & Assert
        await act.Should().ThrowAsync<UnableToHandleEventException>();

        _mockEventHandlerCanHandle.Verify(
            x => x.CanHandleEvent(It.IsAny<DomainEventEnvelope>(), It.IsAny<DummyStateEntity?>()),
            Times.Once);

        _mockEventHandlerCanHandle.Verify(
            x => x.HandleAsync(It.IsAny<DomainEventEnvelope>(), It.IsAny<DummyStateEntity?>(), It.IsAny<CancellationToken?>()),
            Times.Once);
    }

    [Fact]
    public async Task ProcessAsync_WhenHandlerThrowsForCallerCancellation_WrapsHandlerFailure()
    {
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();
        var cancellationException = new OperationCanceledException(cancellation.Token);
        _mockEventHandlerCanHandle.Setup(x =>
                x.HandleAsync(It.IsAny<DomainEventEnvelope>(), It.IsAny<DummyStateEntity?>(), It.IsAny<CancellationToken?>()))
            .ThrowsAsync(cancellationException);

        var act = () => _sut.ProcessAsync(
            DummyDomainEventEnvelopeFixture.CreateForReadyOrder(), _fixtureGenericDomainModel, cancellation.Token);

        var exception = (await act.Should().ThrowAsync<EventHandlerExecutionException>()).Which;
        exception.InnerException.Should().BeSameAs(cancellationException);
    }

    [Fact]
    public async Task ProcessWithCallerCancellationAsync_WhenCallerCancels_InvokesOverrideAndPropagatesCancellation()
    {
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();
        var failure = new OperationCanceledException(cancellation.Token);
        _mockEventHandlerCanHandle.Setup(x =>
                x.HandleAsync(It.IsAny<DomainEventEnvelope>(), _fixtureGenericDomainModel, cancellation.Token))
            .ThrowsAsync(failure);
        var dispatcher = new TrackingDispatcher(_mockEventHandlerCanHandle.Object);

        var act = () => dispatcher.ProcessWithCallerCancellationAsync(
            DummyDomainEventEnvelopeFixture.CreateForReadyOrder(), _fixtureGenericDomainModel, cancellation.Token);

        (await act.Should().ThrowAsync<OperationCanceledException>()).Which.Should().BeSameAs(failure);
        dispatcher.Calls.Should().Be(1);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ProcessAsync_WhenHandlerThrowsUnrelatedCancellation_WrapsHandlerFailure(bool optIn)
    {
        var unrelatedCancellation = new OperationCanceledException("handler canceled independently");
        _mockEventHandlerCanHandle.Setup(x =>
                x.HandleAsync(It.IsAny<DomainEventEnvelope>(), It.IsAny<DummyStateEntity?>(), It.IsAny<CancellationToken?>()))
            .ThrowsAsync(unrelatedCancellation);

        var envelope = DummyDomainEventEnvelopeFixture.CreateForReadyOrder();
        var act = () => optIn
            ? _sut.ProcessWithCallerCancellationAsync(envelope, _fixtureGenericDomainModel, TestContext.Current.CancellationToken)
            : _sut.ProcessAsync(envelope, _fixtureGenericDomainModel, TestContext.Current.CancellationToken);

        var exception = (await act.Should().ThrowAsync<EventHandlerExecutionException>()).Which;
        exception.InnerException.Should().BeSameAs(unrelatedCancellation);
    }

    [Fact]
    public async Task ProcessAsync_WhenAllHandlersWork_ShouldFinish()
    {
        // Act
        var result = await _sut.ProcessAsync(DummyDomainEventEnvelopeFixture.CreateForReadyOrder(),
            _fixtureGenericDomainModel);

        // Assert
        result.Should().BeSameAs(_fixtureGenericDomainModel);

        _mockEventHandlerCanHandle.Verify(
            x => x.CanHandleEvent(It.IsAny<DomainEventEnvelope>(), It.IsAny<DummyStateEntity?>()),
            Times.Once);

        _mockEventHandlerCanHandle.Verify(
            x => x.HandleAsync(It.IsAny<DomainEventEnvelope>(), It.IsAny<DummyStateEntity?>(), It.IsAny<CancellationToken?>()),
            Times.Once);
    }

    [Fact]
    public async Task ProcessAsync_WhenNoHandlersSupportIncomingEvent_ShouldThrowException()
    {
        // Arrange
        _mockEventHandlerCanHandle.Setup(x =>
                x.CanHandleEvent(It.IsAny<DomainEventEnvelope>(), It.IsAny<DummyStateEntity?>()))
            .Returns(false);

        // Act
        var act = async () => await _sut.ProcessAsync(DummyDomainEventEnvelopeFixture.CreateForReadyOrder(),
            _fixtureGenericDomainModel);

        // Act & Assert
        await act.Should().ThrowAsync<NoHandlersForEventException>();
    }

    [Fact]
    public async Task ProcessAsync_WhenNoHandlersInitializeEmptyState_ShouldThrowException()
    {
        // Arrange
        _mockEventHandlerCanHandle.Setup(x =>
            x.HandleAsync(It.IsAny<DomainEventEnvelope>(), It.IsAny<DummyStateEntity?>(), It.IsAny<CancellationToken?>()));

        // Act
        var act = async () => await _sut.ProcessAsync(DummyDomainEventEnvelopeFixture.CreateForReadyOrder(), null);

        // Act & Assert
        await act.Should().ThrowAsync<EmptyStateAfterHandlerDispatchException>();
    }

    [Fact]
    public async Task ProcessAsync_WhenHandlerThrowsNoStateFoundForOptionalEventHandlerException_ShouldMarkAsHandledAndKeepExistingState()
    {
        // Arrange
        _mockEventHandlerCanHandle.Setup(x =>
                x.HandleAsync(It.IsAny<DomainEventEnvelope>(), It.IsAny<DummyStateEntity?>(), It.IsAny<CancellationToken?>()))
            .ThrowsAsync(new NoStateFoundForOptionalEventHandlerException());

        // Act
        var result = await _sut.ProcessAsync(DummyDomainEventEnvelopeFixture.CreateForReadyOrder(), _fixtureGenericDomainModel);

        // Assert
        result.Should().BeSameAs(_fixtureGenericDomainModel);

        _mockEventHandlerCanHandle.Verify(
            x => x.HandleAsync(It.IsAny<DomainEventEnvelope>(), It.IsAny<DummyStateEntity?>(), It.IsAny<CancellationToken?>()),
            Times.Once);
    }

    [Fact]
    public async Task ProcessAsync_WhenOnlyHandlerThrowsNoStateFoundForOptionalEventHandlerException_ShouldNotThrowNoHandlersForEventException()
    {
        // Arrange
        _mockEventHandlerCanHandle.Setup(x =>
                x.HandleAsync(It.IsAny<DomainEventEnvelope>(), It.IsAny<DummyStateEntity?>(), It.IsAny<CancellationToken?>()))
            .ThrowsAsync(new NoStateFoundForOptionalEventHandlerException());

        _mockEventHandlerCannotHandle.Setup(x =>
                x.CanHandleEvent(It.IsAny<DomainEventEnvelope>(), It.IsAny<DummyStateEntity?>()))
            .Returns(false);

        // Act
        var act = async () => await _sut.ProcessAsync(DummyDomainEventEnvelopeFixture.CreateForReadyOrder(),
            _fixtureGenericDomainModel);

        // Act & Assert
        await act.Should().NotThrowAsync<NoHandlersForEventException>();
    }

    [Fact]
    public async Task ProcessAsync_WhenHandlerThrowsNoStateFoundForOptionalEventHandlerException_AndStateIsNull_ShouldThrowEmptyStateAfterHandlerDispatchException()
    {
        // Arrange
        _mockEventHandlerCanHandle.Setup(x =>
                x.HandleAsync(It.IsAny<DomainEventEnvelope>(), It.IsAny<DummyStateEntity?>(), It.IsAny<CancellationToken?>()))
            .ThrowsAsync(new NoStateFoundForOptionalEventHandlerException());

        // Act
        var act = async () => await _sut.ProcessAsync(DummyDomainEventEnvelopeFixture.CreateForReadyOrder(), null);

        // Act & Assert
        await act.Should().ThrowAsync<EmptyStateAfterHandlerDispatchException>();
    }

    private sealed class TrackingDispatcher(IDomainEventHandler<DummyStateEntity> handler)
        : DomainEventHandlerDispatcher<DummyStateEntity>(ImmutableList.Create(handler))
    {
        public int Calls { get; private set; }

        public override Task<DummyStateEntity> ProcessAsync(DomainEventEnvelope domainEvent, DummyStateEntity? entityState,
            CancellationToken? cancellationToken = null)
        {
            Calls++;
            return base.ProcessAsync(domainEvent, entityState, cancellationToken);
        }
    }
}
