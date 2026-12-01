# Anarchy.Toolkit.Infrastructure.Telemetry.StatsD

Optional DogStatsD integration for `Anarchy.Toolkit.Core.Telemetry`. It uses the
[DogStatsD .NET client](https://github.com/DataDog/dogstatsd-csharp-client), not a process-wide static client. The
application supplies the endpoint, prefix, global tags and other client settings; no application or organization
defaults are assumed.

```csharp
using Anarchy.Toolkit.Infrastructure.Telemetry.StatsD;
using Anarchy.Toolkit.Infrastructure.Telemetry.StatsD.Extensions.Microsoft.Extensions.DependencyInjection;
using StatsdClient;

services.AddStatsDTelemetry(new StatsdConfig {
    StatsdServerName = settings.MetricsHost,
    StatsdPort = settings.MetricsPort,
    Prefix = settings.MetricsPrefix
}, useDistributions: true);
```

Or pass `new ModuleStatsDTelemetry(config => /* build StatsdConfig from config */)` to `ModuleTelemetry`, or call
`AddStatsDTelemetry` from your own `ModuleTelemetryBase` alongside your logging setup. No configuration section is
assumed. It can be called before or after `AddCoreTelemetry`; the StatsD recorder becomes the active
`IMetricRecorder`, while a recorder registered later wins. A custom `ICoreTelemetry` or `AppTelemetry` is retained
and must use the recorder itself. This replaces the standard meter for toolkit metrics, rather than duplicating them
to both destinations; independently instrumented .NET meters are unaffected.

Counters and gauges map to DogStatsD counts and gauges. Histograms and durations map to DogStatsD histograms, or
distributions when `useDistributions` is true. The existing boolean overload records durations in **seconds**.
The options overload also defaults to histograms and seconds, but allows milliseconds explicitly:

```csharp
services.AddStatsDTelemetry(config, new StatsDTelemetryOptions {
    UseDistributions = true,
    DurationUnit = StatsDDurationUnit.Milliseconds
});
```

The same options can be passed to `ModuleStatsDTelemetry` or `StatsDMetricRecorder`. Durations are histogram or
distribution samples, not DogStatsD timers, and only duration samples are converted; ordinary histogram values are
unchanged. DogStatsD samples do not carry a unit: align dashboards and alerts with the selected unit and avoid mixing
seconds and milliseconds for the same metric. The recorder copies options when constructed.

Non-null tags are formatted with invariant culture (booleans lowercase); null tags are omitted. Counts pass through
the client's double-valued API and can lose integer precision above 2^53. DogStatsD tags, histograms and distributions
are protocol extensions: verify that your StatsD-compatible receiver supports the selected metric types and tags.

The provider creates and configures its own client when first resolved, and disposes it (flushing buffered metrics)
with the service provider. Configuration failures throw on resolution. For short-lived or serverless invocations,
set the client's `SynchronousMode`. The toolkit flushes the active recorder for you: its Lambda entry points
(`AwsWebAppEntryPointBase`, `AwsWebAppMultiTriggerEntryPointBase`, `LambdaJobEntryPointBase.InvokeAsync`) after every
invocation, and hosts built on `DiFactory.AddDefaults` (web, job and worker startups) when they stop. Elsewhere, flush
at your own boundary:

```csharp
await services.FlushMetricsAsync(cancellationToken); // Anarchy.Toolkit.Core.Telemetry.Extensions.System
```

The toolkit's flush never throws: a failure is logged as a warning. Check `AppTelemetry.Metrics`, not a separately resolved
StatsD client or recorder: custom telemetry and later recorder registrations may select something else. Decorators
must implement the capability themselves and forward it if appropriate. DogStatsD's flush is synchronous and may block; the cancellation token is checked before calling it but
cannot interrupt it. Called directly, `FlushAsync` exceptions propagate. Client-reported errors are logged as warnings; UDP delivery is best effort and
cannot confirm receipt. Follow the client's documentation for buffering, transport and environment variables.
`StatsDMetricRecorder` can also wrap a caller-owned,
already configured `IDogStatsd` directly and never disposes it.

The client sends UDP to the configured host and port, so a Datadog Lambda extension or an agent sidecar listening on
`localhost:8125` receives the metrics on AWS Lambda and ECS alike.

## Ordering with a decorator

`AddStatsDTelemetry` (and `ModuleStatsDTelemetry`) add the recorder with a plain `Add`: it is the toolkit's one
deliberate replacement of `IMetricRecorder`, and a recorder or decorator registered earlier is bypassed. Call it once
per application, in the company telemetry module, and register your `IMetricRecorder` decorator right after it in the
same module. No toolkit module applied by default calls `AddStatsDTelemetry`, so nothing replaces the decorator later.
There is no prefix or constant-tag option on the recorder: add them in the decorator (or in the `StatsdConfig`'s
`Prefix` and `ConstantTags`). See [decorating the recorder](https://anarchy-io.github.io/anarchy-toolkit/guides/observability.html#decorating-the-recorder)
for a worked example that also forwards `IFlushableMetricRecorder`.

## Releases

See the [release notes](RELEASE-NOTES.md) for the complete release history.
