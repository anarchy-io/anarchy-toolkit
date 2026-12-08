using Anarchy.Toolkit.Core.Events.Local;
using Anarchy.Toolkit.Testing.Core.Events.Mock;
using Anarchy.Toolkit.Tests.Unit.Testing.Core.Events.Dummy;
using AwesomeAssertions;
using Moq;

namespace Anarchy.Toolkit.Tests.Unit.Testing.Core.Events.Mock;

public sealed class LocalEventHandlerMockerTest
{
    [Fact]
    public async Task Mock_WithCallback_ForwardsEventAndCancellationToken()
    {
        var @event = new ExampleLocalEvent();
        var cancellationToken = new CancellationToken(canceled: true);
        ILocalEvent? capturedEvent = null;
        CancellationToken? capturedToken = null;
        var mock = LocalEventHandlerMocker.Mock<ExampleLocalEvent>((received, token) => {
            capturedEvent = received;
            capturedToken = token;
            return Task.CompletedTask;
        });

        await mock.Object.HandleAsync(@event, cancellationToken);

        capturedEvent.Should().BeSameAs(@event);
        capturedToken.Should().Be(cancellationToken);
        mock.Verify(handler => handler.HandleAsync(@event, cancellationToken), Times.Once);
    }

    [Fact]
    public async Task Mock_WithoutCallback_CompletesSuccessfully()
    {
        var mock = LocalEventHandlerMocker.Mock<ExampleLocalEvent>();

        await mock.Object.HandleAsync(new ExampleLocalEvent());

        mock.Verify(handler => handler.HandleAsync(It.IsAny<ExampleLocalEvent>(), It.IsAny<CancellationToken?>()), Times.Once);
    }
}
