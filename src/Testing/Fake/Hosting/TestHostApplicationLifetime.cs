using Microsoft.Extensions.Hosting;

namespace Anarchy.Toolkit.Testing.Fake.Hosting;

/// <summary>
/// An in-memory <see cref="IHostApplicationLifetime"/> fake that exposes lifecycle signals and records stop requests.
/// </summary>
public sealed class TestHostApplicationLifetime : IHostApplicationLifetime, IDisposable
{
    private readonly CancellationTokenSource _applicationStarted = new();
    private readonly CancellationTokenSource _applicationStopping = new();
    private readonly CancellationTokenSource _applicationStopped = new();
    private int _stopApplicationCallCount;

    /// <inheritdoc/>
    public CancellationToken ApplicationStarted => _applicationStarted.Token;

    /// <inheritdoc/>
    public CancellationToken ApplicationStopping => _applicationStopping.Token;

    /// <inheritdoc/>
    public CancellationToken ApplicationStopped => _applicationStopped.Token;

    /// <summary>The number of calls made to <see cref="StopApplication"/>.</summary>
    public int StopApplicationCallCount => Volatile.Read(ref _stopApplicationCallCount);

    /// <summary>Signals that the application has started.</summary>
    public void SignalStarted() => _applicationStarted.Cancel();

    /// <summary>
    /// Records a stop request and cancels <see cref="ApplicationStopping"/>.
    /// </summary>
    public void StopApplication()
    {
        Interlocked.Increment(ref _stopApplicationCallCount);
        _applicationStopping.Cancel();
    }

    /// <summary>Signals that the application has stopped.</summary>
    public void SignalStopped() => _applicationStopped.Cancel();

    /// <inheritdoc/>
    public void Dispose()
    {
        _applicationStarted.Dispose();
        _applicationStopping.Dispose();
        _applicationStopped.Dispose();
    }
}
