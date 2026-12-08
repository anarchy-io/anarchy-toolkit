using Anarchy.Toolkit.Core.Entity;
using Anarchy.Toolkit.Core.Events.Domain;
using System.Collections.Immutable;

namespace Anarchy.Toolkit.Testing.Core.Events.Fixture;

/// <summary>
/// Builds the real domain-event dispatcher from an explicit ordered handler list.
/// </summary>
/// <typeparam name="T">The aggregate state type.</typeparam>
public sealed class DomainEventHandlerDispatcherFixture<T>
    where T : IEntity
{
    private readonly ImmutableList<IDomainEventHandler<T>> _handlers;

    /// <summary>
    /// Creates a fixture from handlers in the order the dispatcher should invoke them.
    /// </summary>
    /// <param name="handlers">The explicitly ordered handlers.</param>
    public DomainEventHandlerDispatcherFixture(IEnumerable<IDomainEventHandler<T>> handlers)
    {
        ArgumentNullException.ThrowIfNull(handlers);
        _handlers = ImmutableList.CreateRange(handlers);
    }

    /// <summary>
    /// Builds a fresh real dispatcher using the configured ordered handlers.
    /// </summary>
    /// <returns>A new dispatcher.</returns>
    public DomainEventHandlerDispatcher<T> Build() => new(_handlers);
}
