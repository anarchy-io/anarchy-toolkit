using Anarchy.Toolkit.Core.Events.Local;
using Moq;

namespace Anarchy.Toolkit.Testing.Core.Events.Mock;

/// <summary>
/// Creates a loose Moq substitute for an in-process event handler.
/// </summary>
public static class LocalEventHandlerMocker
{
    /// <summary>
    /// Creates a mock whose default behavior completes successfully, or delegates to the supplied handler callback.
    /// </summary>
    /// <typeparam name="TEvent">The local event type.</typeparam>
    /// <param name="handleAsync">Optional behavior delegate for capturing the event, failing, or observing cancellation.</param>
    /// <returns>The configured mock, available for scenario-specific setup and verification.</returns>
    public static Mock<ILocalEventHandler<TEvent>> Mock<TEvent>(
        Func<TEvent, CancellationToken?, Task>? handleAsync = null)
        where TEvent : ILocalEvent
    {
        var mock = new Mock<ILocalEventHandler<TEvent>>();
        mock.Setup(handler => handler.HandleAsync(It.IsAny<TEvent>(), It.IsAny<CancellationToken?>()))
            .Returns((TEvent @event, CancellationToken? cancellationToken) =>
                handleAsync?.Invoke(@event, cancellationToken) ?? Task.CompletedTask);

        return mock;
    }
}
