using Anarchy.Toolkit.Core.Health.Checks;

namespace Anarchy.Toolkit.Testing.Core.Health.Fake;

/// <summary>
/// A configurable in-memory <see cref="IHealthCheck"/> fake that returns one supplied outcome.
/// </summary>
public class HealthCheckFake : IHealthCheck
{
    private readonly Func<HealthCheckOutcome> _outcomeFactory;

    /// <summary>
    /// Creates a fake that returns the supplied outcome.
    /// </summary>
    /// <param name="outcome">The outcome returned by each non-cancelled invocation.</param>
    public HealthCheckFake(HealthCheckOutcome outcome)
    {
        ArgumentNullException.ThrowIfNull(outcome);
        _outcomeFactory = () => outcome;
    }

    /// <summary>
    /// Creates a named fake outcome with zero duration and the supplied result.
    /// </summary>
    /// <param name="name">The name reported by the check.</param>
    /// <param name="result">The health result, defaulting to passed.</param>
    public HealthCheckFake(string name, HealthCheckResult result = HealthCheckResult.Passed)
    {
        _outcomeFactory = () => new HealthCheckOutcome(name, result, TimeSpan.Zero);
    }

    /// <inheritdoc/>
    /// <remarks>A canceled token produces a canceled task; otherwise the configured outcome is returned unchanged.</remarks>
    public virtual Task<HealthCheckOutcome> RunAsync(CancellationToken? cancellationToken = null)
    {
        cancellationToken?.ThrowIfCancellationRequested();
        return Task.FromResult(_outcomeFactory());
    }
}
