using Anarchy.Toolkit.Testing.Core.Events.Fixture;
using Anarchy.Toolkit.Testing.Core.Events.Mock;
using Anarchy.Toolkit.Tests.Unit.Core.Events.Dummy;
using AwesomeAssertions;
using Moq;

namespace Anarchy.Toolkit.Tests.Unit.Testing.Core.Events.Fixture;

public sealed class DomainEventHandlerDispatcherFixtureTest
{
    [Fact]
    public async Task Build_UsesHandlersInTheSuppliedOrderAndThreadsState()
    {
        var eventEnvelope = new DomainEventEnvelopeFixture().Build();
        var initialState = new DummyStateEntity { AggregateId = "order-42", Status = "new" };
        var firstState = new DummyStateEntity { AggregateId = "order-42", Status = "validated" };
        var finalState = new DummyStateEntity { AggregateId = "order-42", Status = "completed" };
        var seenStates = new List<DummyStateEntity?>();
        var first = DomainEventHandlerMocker.Mock<DummyStateEntity>(handleAsync: (_, _, _) =>
            Task.FromResult(firstState));
        var second = DomainEventHandlerMocker.Mock<DummyStateEntity>(handleAsync: (_, state, _) => {
            seenStates.Add(state);
            return Task.FromResult(finalState);
        });
        var dispatcher = new DomainEventHandlerDispatcherFixture<DummyStateEntity>([first.Object, second.Object]).Build();

        var result = await dispatcher.ProcessAsync(eventEnvelope, initialState);

        result.Should().BeSameAs(finalState);
        seenStates.Should().ContainSingle().Which.Should().BeSameAs(firstState);
        first.Verify(handler => handler.HandleAsync(eventEnvelope, initialState, It.IsAny<CancellationToken?>()), Times.Once);
        second.Verify(handler => handler.HandleAsync(eventEnvelope, firstState, It.IsAny<CancellationToken?>()), Times.Once);
    }
}
