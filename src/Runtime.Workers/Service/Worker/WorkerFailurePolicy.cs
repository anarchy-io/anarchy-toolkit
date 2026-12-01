namespace Anarchy.Toolkit.Runtime.Workers.Service.Worker;

/// <summary>Determines how a monitored worker handles a fatal failure.</summary>
public enum WorkerFailurePolicy
{
    /// <summary>Record the failure and end only this worker.</summary>
    Swallow,
    /// <summary>Record the failure and request that the host stop.</summary>
    StopHost,
    /// <summary>Record and rethrow the failure to the hosting infrastructure.</summary>
    Rethrow
}
