namespace Anarchy.Toolkit.Infrastructure.Persistence.Db.Service.Storage.Database.Exceptions;

/// <summary>
/// Thrown when idle connections of a database connection pool cannot be disposed. The pool has already removed every
/// idle connection, so it stays usable; each failure is in <see cref="AggregateException.InnerExceptions"/>.
/// </summary>
/// <param name="failures">The exceptions raised while disposing the connections, one per connection.</param>
public class DbConnectionPoolDisposalException(IReadOnlyCollection<Exception> failures)
    : AggregateException($"Failed to dispose {failures.Count} idle connection(s) of the database connection pool", failures)
{
    /// <summary>The number of connections that could not be disposed.</summary>
    public int FailedConnectionCount => InnerExceptions.Count;
}
