namespace Anarchy.Toolkit.Runtime.Workers.Service.Worker;

/// <summary>Optional retry and failure behavior for a resilient worker.</summary>
public sealed class ResilientWorkerOptions
{
    /// <summary>Maximum retries after the first attempt; defaults to effectively unlimited.</summary>
    public int MaxRetryAttempts { get; init; } = int.MaxValue;

    /// <summary>Upper bound on the quadratic retry delay; defaults to 120 seconds.</summary>
    public TimeSpan MaxRetryDelay { get; init; } = TimeSpan.FromSeconds(120);

    /// <summary>Cooperative timeout per attempt; null disables it.</summary>
    public TimeSpan? AttemptTimeout { get; init; }

    /// <summary>Policy applied after retries are exhausted; defaults to swallowing the failure.</summary>
    public WorkerFailurePolicy FailurePolicy { get; init; } = WorkerFailurePolicy.Swallow;
}
