namespace Anarchy.Toolkit.Core.Telemetry;

/// <summary>Optional capability for a metric recorder that can flush buffered metrics.</summary>
/// <remarks>
/// Implementations may have different delivery and cancellation guarantees. A recorder decorator can implement this
/// interface and forward the call to its underlying recorder when that recorder supports it. Callers should inspect
/// the active recorder rather than resolve a separate capability that may refer to a different recorder.
/// </remarks>
public interface IFlushableMetricRecorder
{
    /// <summary>Requests a flush of buffered metrics.</summary>
    /// <param name="cancellationToken">Cancellation for implementations that support it.</param>
    /// <returns>A task representing the flush operation.</returns>
    Task FlushAsync(CancellationToken? cancellationToken = null);
}
