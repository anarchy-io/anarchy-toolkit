using Anarchy.Toolkit.Core.Entity;
using Anarchy.Toolkit.Core.Events.Domain;
using Anarchy.Toolkit.Core.Events.Envelopes;
using Moq;

namespace Anarchy.Toolkit.Testing.Core.Events.Mock;

/// <summary>
/// Creates a loose Moq substitute for a domain-event handler with an explicit event-match result and optional handler callback.
/// </summary>
public static class DomainEventHandlerMocker
{
    /// <summary>
    /// Creates a mock that returns <paramref name="canHandle"/> from <see cref="IDomainEventHandler{T}.CanHandleEvent"/>.
    /// When supplied, <paramref name="handleAsync"/> receives the exact event, current state and cancellation token.
    /// </summary>
    /// <typeparam name="T">The aggregate state type.</typeparam>
    /// <param name="canHandle">Whether the mocked handler accepts an event by default.</param>
    /// <param name="handleAsync">Optional behavior delegate. It may capture inputs, return a result, throw, or observe cancellation.</param>
    /// <returns>The configured mock, available for scenario-specific setup and verification.</returns>
    public static Mock<IDomainEventHandler<T>> Mock<T>(
        bool canHandle = true,
        Func<DomainEventEnvelope, T?, CancellationToken?, Task<T>>? handleAsync = null)
        where T : IEntity
    {
        var mock = new Mock<IDomainEventHandler<T>>();
        mock.Setup(handler => handler.CanHandleEvent(It.IsAny<DomainEventEnvelope>(), It.IsAny<T?>()))
            .Returns(canHandle);

        if (handleAsync is not null)
        {
            mock.Setup(handler => handler.HandleAsync(
                    It.IsAny<DomainEventEnvelope>(), It.IsAny<T?>(), It.IsAny<CancellationToken?>()))
                .Returns((DomainEventEnvelope domainEvent, T? state, CancellationToken? cancellationToken) =>
                    handleAsync(domainEvent, state, cancellationToken));
        }

        return mock;
    }
}
