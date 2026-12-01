# Anarchy.Toolkit.Runtime.Aws

> Part of [Anarchy I/O Toolkit](https://anarchy-io.github.io/anarchy-toolkit/overview/), a .NET developer platform · **Pillar:** [Infrastructure](https://anarchy-io.github.io/anarchy-toolkit/overview/#the-three-pillars) · **Layer:** Runtime · [Package catalog](https://anarchy-io.github.io/anarchy-toolkit/packages/)

AWS Lambda hosting for toolkit jobs and event handlers.

```bash
dotnet add package Anarchy.Toolkit.Runtime.Aws
```

- Derive Lambda functions from `LambdaJobEntryPointBase<TStartup>`; the host is built once per execution environment.
- Override `ConfigureHostBuilder(IHostBuilder)` to customise the host before the toolkit first evaluates the environment; the entry point registers `IAppHostContext` with `HostKind.LambdaJob`.
- Start each invocation with `BeginInvocation()`, which stores the invocation's X-Ray trace id and opens a service scope.

## When to use it

Use this package for jobs deployed as AWS Lambda functions. Local jobs and workers only need `Anarchy.Toolkit.Runtime`.

## How to use it

```csharp
public sealed class EntryPointLambda : LambdaJobEntryPointBase<JobStartup>
{
    public async Task HandleAsync()
    {
        await using var scope = BeginInvocation();
        await scope.ServiceProvider.GetRequiredService<JobService>().RunAsync("scheduled");
    }
}
```

`InvokeAsync(services => ...)` runs the same scope around a handler. When the application registers the heartbeat (`AddHeartbeat` from `Anarchy.Toolkit.Runtime.Workers`), it increments `lambda_job_entry_point.invoke_async.heartbeat` per invocation, tagged `phase=start` and then `phase=end` with `success`; the end beat is recorded when the handler throws too, and the handler's exception is rethrown unchanged. There is no timer. Override `HeartbeatMetricSuffix` to enable it without that package.

`InvokeAsync` flushes buffered metrics at the end of every invocation, after the end beat, when the active recorder implements `IFlushableMetricRecorder` (for example DogStatsD); a failed flush is logged, never thrown. Handlers that use `BeginInvocation` directly call `App.Services.FlushMetricsAsync()` themselves.

See the [package catalog](https://anarchy-io.github.io/anarchy-toolkit/packages/) and [toolkit overview](https://anarchy-io.github.io/anarchy-toolkit/overview/).

## Releases

See the [release notes](RELEASE-NOTES.md) for the complete release history.
