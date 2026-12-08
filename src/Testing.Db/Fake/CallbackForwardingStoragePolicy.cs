using Anarchy.Toolkit.Core.Persistence.Abstractions.Entity.Storage;
using Anarchy.Toolkit.Core.Persistence.Abstractions.Service.Storage;

namespace Anarchy.Toolkit.Testing.Db.Fake;

/// <summary>
/// A minimal <see cref="IStoragePolicy{TStorage}"/> fake that forwards a supplied envelope and cancellation token to the callback.
/// </summary>
/// <remarks>
/// This fake does not open or pool a connection, create a transaction, retry, record telemetry or translate exceptions.
/// The test supplies the envelope explicitly; only the callback's actual behavior is executed.
/// </remarks>
/// <typeparam name="TStorage">The storage connection or other storage object supplied to the callback.</typeparam>
public sealed class CallbackForwardingStoragePolicy<TStorage> : IStoragePolicy<TStorage>
{
    /// <summary>
    /// Creates a callback-forwarding policy for the supplied envelope.
    /// </summary>
    /// <param name="dataStorage">The exact envelope forwarded to every operation callback.</param>
    public CallbackForwardingStoragePolicy(StorageConnectionEnvelopeBase<TStorage> dataStorage)
    {
        ArgumentNullException.ThrowIfNull(dataStorage);
        DataStorage = dataStorage;
    }

    /// <summary>The envelope supplied to callbacks.</summary>
    public StorageConnectionEnvelopeBase<TStorage> DataStorage { get; }

    /// <inheritdoc/>
    public Task<TResult> ExecuteAsync<TResult>(
        StoragePolicyCallback<TStorage, TResult> callback,
        string? operationName = null,
        CancellationToken? cancellationToken = null)
    {
        ArgumentNullException.ThrowIfNull(callback);
        return callback(DataStorage, cancellationToken);
    }
}
