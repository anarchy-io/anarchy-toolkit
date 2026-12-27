# Anarchy.Toolkit.Runtime.Aws

> Part of [Anarchy I/O Toolkit](https://anarchy-io.github.io/anarchy-toolkit/overview/), a .NET developer platform · **Pillar:** [Infrastructure](https://anarchy-io.github.io/anarchy-toolkit/overview/#the-three-pillars) · **Layer:** Runtime · [Package catalog](https://anarchy-io.github.io/anarchy-toolkit/packages/)

AWS Lambda hosting for toolkit jobs and event handlers.

```bash
dotnet add package Anarchy.Toolkit.Runtime.Aws
```

- Derive Lambda functions from `LambdaJobEntryPointBase<TStartup>`; the host is built once per execution environment.
- Override `ConfigureHostBuilder(IHostBuilder)` to customise the host before the toolkit first evaluates the environment; the entry point registers `IAppHostContext` with `HostKind.LambdaJob`.
- Start each invocation with `BeginInvocation()`, which stores the invocation's X-Ray trace id and opens a service scope.
- Derive functions triggered by an SQS queue from `SqsLambdaJobEntryPointBase<TStartup>`, which reports failures per message.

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

### SQS queues with partial batch failure

`SqsLambdaJobEntryPointBase<TStartup>` exposes the function handler, `HandleAsync(SQSEvent, ILambdaContext)`, and calls `HandleMessageAsync` for each message:

```csharp
public sealed class EntryPointLambda : SqsLambdaJobEntryPointBase<JobStartup>
{
    protected override Task HandleMessageAsync(
        IServiceProvider services, InboundMessage message, ILambdaContext context) =>
        services.GetRequiredService<IOrderHandler>().HandleAsync(message);
}
```

> **Enable `ReportBatchItemFailures`** in the `FunctionResponseTypes` of the function's event source mapping. Without it Lambda ignores the response and deletes the whole batch, **including the messages that failed**. See [partial batch responses](https://docs.aws.amazon.com/lambda/latest/dg/services-sqs-errorhandling.html#services-sqs-batchfailurereporting).

Each record is mapped with `InboundMessageMapper` (compressed bodies included) and handled inside its correlation scope, which uses the registered `CorrelationIdOptions`. The outcome depends on how `HandleMessageAsync` ends:

| Outcome | Logged | Message |
|---|---|---|
| Completes | Information | Acknowledged (deleted) |
| Throws `NonRetryableMessageException` | Error | Acknowledged: it is not redelivered and does not reach the dead-letter queue |
| Throws anything else, `OperationCanceledException` included | Error | Reported as failed, and redelivered |
| The record cannot be mapped (e.g. an empty body) | Error | Reported as failed, and redelivered |

- A failed record never stops the batch: the remaining ones are still attempted. Configure a dead-letter queue so that messages that keep failing leave the queue.
- One service scope serves the whole batch. Create a scope per message in the handler when scoped state must not be shared.
- The heartbeat and the metrics flush work as in `InvokeAsync`. Record failures do not fail the invocation, so the `end` beat still has `success=true`, and Lambda's own `Errors` metric does not count them: alert on the error logs or the dead-letter queue.
- **FIFO queues:** the base does not stop at the first failure, as AWS requires to preserve the order, so a redelivered message can be handled after later messages of its group. Use a batch size of 1 when the order matters.

## Lambda SnapStart

With [SnapStart](https://docs.aws.amazon.com/lambda/latest/dg/snapstart.html) Lambda initializes the function once,
freezes it, and restores copies of it. Register an `IProcessSnapshotParticipant` (`Anarchy.Toolkit.Core`) to act on both
events; the entry point registers the hooks, and without SnapStart they never run:

```csharp
public sealed class CatalogWarmUp(ICatalog catalog) : IProcessSnapshotParticipant
{
    public Task BeforeSnapshotAsync() => catalog.LoadAsync();
}

services.AddProcessSnapshotParticipant<CatalogWarmUp>();
```

- Before the snapshot, participants run in ascending `Order` (default `0`); after a restore, in descending order. The
  database pools of the provider modules use the highest order, so they are cleared after your warm-up and before
  anything else on restore.
- A failing participant is logged and the others still run. Participants are singletons.
- Warm-up belongs to the application: authenticate, exercise serializers, or send requests from a participant.

See the [package catalog](https://anarchy-io.github.io/anarchy-toolkit/packages/) and [toolkit overview](https://anarchy-io.github.io/anarchy-toolkit/overview/).

## Releases

See the [release notes](RELEASE-NOTES.md) for the complete release history.
