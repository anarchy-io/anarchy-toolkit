# Anarchy.Toolkit.Core.Health

> Part of [Anarchy I/O Toolkit](https://anarchy-io.github.io/anarchy-toolkit/overview/), a .NET developer platform · **Pillar:** [Infrastructure](https://anarchy-io.github.io/anarchy-toolkit/overview/#the-three-pillars) · **Layer:** Core · [Package catalog](https://anarchy-io.github.io/anarchy-toolkit/packages/)

Shared health-check contracts and report models for service endpoints.

```bash
dotnet add package Anarchy.Toolkit.Core.Health
```

- Implement `IHealthCheck` or derive from `HealthCheckBase` for timed, exception-safe checks.
- Use `HealthCheckReport.RunAsync(reports)` to run reports in parallel and aggregate their results.
- `HealthCheckOutcome`, `ExceptionReport`, `IBuildMetadata`, `ApplicationInformation` and `ApplicationRunbookUriAttribute` provide shared health and status metadata.
- `IHealthResponseWriter`, `HealthEndpointOptions` and `HealthEndpointDispatcher` define the health endpoint contract every toolkit host serves.
- `IHealthCheck` is the toolkit's own interface, not Microsoft's; `MicrosoftHealthCheckAdapter` (`AddMicrosoftHealthCheck<T>(name)`) runs a `Microsoft.Extensions.Diagnostics.HealthChecks.IHealthCheck`, such as an open-source Redis or DynamoDB check, as a toolkit check.

## When to use it

Use this package to describe dependency checks independently of the HTTP host. It is suitable for checks such as a database ping or a downstream service probe; the web and worker packages can expose the results using the same model.

## How to use it

Implement a report for each dependency. Return normally for a passing check and throw on failure; the base class records the duration and converts exceptions into failed results. Caller-requested cancellation is propagated.

```csharp
using Anarchy.Toolkit.Core.Health.Checks;

public sealed class ExampleHealthReport : HealthCheckBase
{
    protected override string Name => "example_dependency";

    protected override async Task CheckAsync(CancellationToken cancellationToken)
    {
        // Replace with a real, bounded dependency check.
        await Task.Delay(1, cancellationToken);
    }
}
```

Register checks with `services.AddHealthCheck<ExampleHealthReport>()`: they are scoped `IHealthCheck` services, they add up with the providers' checks (`AddPostgresHealthReports()` and the like), and every toolkit runner resolves them from a new scope per request. Or call `HealthCheckReport.RunAsync(reports)` to aggregate them directly. A successful placeholder check does not establish that a real dependency is healthy.

A legacy `IReadOnlyCollection<IHealthCheck>` registration is still read by the toolkit runners (`GetHealthChecks()`) during the migration; replace it with `AddHealthCheck<T>()`.

## Health endpoints

| Path (`HealthEndpointOptions`) | Default writer | Status |
|---|---|---|
| `InstancePath` = `/health/instance` | `{"status":"healthy"}` | `200` |
| `ServicesPath` = `/health/services` | the `HealthCheckReport` as JSON (`Passed`, `Duration`, `Tests` with `Name`, `Result`, `TestedAt`, `Duration`, `Problem`) | `200`, `500` when a check fails |
| `StatusPath` = `/health/status` | `ApplicationStatusOutput` (snake_case: `artifact_id`, `version`, `git_sha1`, `up_since`, `up_duration`, ...) | `200` |

The endpoints are anonymous. `IHealthResponseWriter` is stream based: each method writes the body and returns the HTTP status code, so a company contract (for example `200` with `is_healthy=false`) is one class, registered before the toolkit's `TryAdd` default. A writer always receives the full report (name, outcome, duration, timestamp and exception of every check). `ExposeDetails` (`null` by default: on locally, off in deployed environments) only decides whether the default writer shows exception text; it sets `Problem` to `null` and keeps the outcomes.

```csharp
services
    .AddHealthCheck<ExampleHealthReport>()
    .AddMicrosoftHealthCheck<RedisHealthCheck>("redis")
    .AddToolkitHealthEndpoints(options => options.ServicesPath = "/health/service")
    .AddSingleton<IHealthResponseWriter, MyCompanyHealthWriter>();
```

### Breaking changes in this release line

- `ApplicationInformation` and its `OperatingSystemInfo` helper moved here from `Anarchy.Toolkit.Runtime.Workers`, to the namespaces `Anarchy.Toolkit.Core.Health.Status` and `Anarchy.Toolkit.Core.Health.Helpers.OperatingSystems`; there is no type forwarding, so update the `using` directives and recompile.
- The health runners take `IEnumerable<IHealthCheck>` instead of `IReadOnlyCollection<IHealthCheck>` (`HealthController`, `ApplicationHealthApi`), a source and binary change.
- Deployed environments no longer show exception text in `/health/services` by default; set `ExposeDetails = true` if your monitoring reads it.

The [Runtime.Web](https://www.nuget.org/packages/Anarchy.Toolkit.Runtime.Web) and [Runtime.Workers](https://www.nuget.org/packages/Anarchy.Toolkit.Runtime.Workers) packages expose health endpoints. See the [toolkit overview](https://anarchy-io.github.io/anarchy-toolkit/overview/).

## Releases

See the [release notes](RELEASE-NOTES.md) for the complete release history.
