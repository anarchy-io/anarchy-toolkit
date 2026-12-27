# Anarchy.Toolkit.Infrastructure.Persistence.Db

> Part of [Anarchy I/O Toolkit](https://anarchy-io.github.io/anarchy-toolkit/overview/), a .NET developer platform · **Pillar:** [Infrastructure](https://anarchy-io.github.io/anarchy-toolkit/overview/#the-three-pillars) · **Layer:** Infrastructure · [Package catalog](https://anarchy-io.github.io/anarchy-toolkit/packages/)

Provider-agnostic relational persistence infrastructure for toolkit database adapters.

```bash
dotnet add package Anarchy.Toolkit.Infrastructure.Persistence.Db
```

- `IDbDialect`, connection-pool and options bases, unit of work, resilience policy and retry builder provide the common database layer.
- Build repositories on the reader, writer and batch-writer bases; database health reports use the dialect's health-check SQL.
- For event-store bases and transactional Outbox contracts, use `Anarchy.Toolkit.Infrastructure.Persistence.Db.Events`; applications implement their own Outbox repositories.
- Use a provider adapter for PostgreSQL, Oracle or MySQL, or implement a new dialect and adapter.

## When to use it

Use this package when implementing a relational adapter or shared repository behavior. Most applications should reference a provider-specific adapter instead: this package supplies common policies and base classes but does not choose a driver, provision a schema or provide concrete SQL for an application's tables.

## How to use it

1. Select an existing provider, or implement `IDbDialect`, connection-string and pool types, a unit of work, retry policy and provider-specific repository bases for a new database.
2. Derive concrete reader/writer repositories and provide their SQL and mappings.
3. Configure reader and writer hosts, credentials, command timeout and resilience settings at the host. `DbConnectionOptions.MaximumPoolSize` defaults to 100 and is applied by the included providers.
4. Register the provider module and optional health reports, then inject the repository and unit-of-work abstractions into application services. Define transaction and retry boundaries explicitly, especially when an operation has non-database side effects.

A unit-of-work instance rejects nested and concurrent sessions. The code that starts a session owns its transaction:
`RunInJoinedSessionAsync` lets a participant, such as an aggregate called by a UseCase, share the caller's transaction
without being able to begin, commit or roll it back (`TransactionNotOwnedException`), and
`RunInJoinedOrManagedSessionAsync` joins the caller's transaction when there is one and otherwise owns a managed session.
`BeginAsync`, `CommitAsync` and `RollbackAsync` only act on the session the instance started in the current async flow.

A transaction is rolled back only when it exists and is still pending, including one a `RunInSessionAsync` callback left
open, and a rolled-back or abandoned transaction publishes `RolledBackUowTransactionLocalEvent`. Cancellation is
observed while connecting, beginning, running the callback and just before an automatic commit, and propagates after
rollback and cleanup, which use an uncancelled token; a commit is never interrupted once started. If rollback also
fails, inspect the original exception's `Data` for `UnitOfWork.RollbackFailure`; if cleanup fails while another exception
is already being propagated, inspect that exception's `Data` for `UnitOfWork.CleanupFailure`. Connections are discarded
after a failed begin, commit, rollback or transaction disposal instead of being returned to the pool. Each session can
start only one transaction; further calls to `BeginAsync` fail with `TransactionAlreadyActiveException`. If transaction
and connection cleanup both fail, the connection failure is available on the transaction failure under
`UnitOfWork.ConnectionCleanupFailure`.

See [adding a database provider](https://anarchy-io.github.io/anarchy-toolkit/guides/database-providers.html#adding-a-database-provider) and the [persistence notes](https://anarchy-io.github.io/anarchy-toolkit/guides/database-providers.html#provider-notes), including known limitations.

## Options

`DbResilienceOptions` sets the retries next to `RetryCount`: `BackoffBase` (default 2 seconds, doubled per attempt, so
2 s, 4 s, 8 s, ...), `MaximumBackoff` (default none), `UseJitter` (default `false`) and `AdditionalTransientErrors`
(predicates retried on top of the dialect). `DbConnectionOptions` adds `ConnectionTimeout` (10 seconds),
`MinimumPoolSize` (1) and `MaximumPoolSize` (100); providers add their keepalive, idle and lifetime settings. See the
[options table](https://anarchy-io.github.io/anarchy-toolkit/guides/database-providers.html#options-and-defaults) and
[several providers in one process](https://anarchy-io.github.io/anarchy-toolkit/guides/database-providers.html#several-providers-in-one-process).

## Metrics

Each `DbPolicyBase` execution records `<policy_class>.execute_async.execution_time`, a duration in seconds measured
from before the connection is acquired, tagged:

| Tag | Value |
|---|---|
| `success` | `true`, or `false` when the callback or the connection acquisition failed |
| `operation_name` | the name passed to `ExecuteAsync` (the repository bases pass the SQL file name); the calling member's name when none is passed on a call through the policy class |

The callback alone is recorded as `<policy_class>.execute_async.query_time`, retries as
`db_async_retry_policy_builder.on_retry.retry`, and pool use as `<pool_class>.connect_async.connect` and
`<pool_class>.release_async.release`, tagged `pool` (`writer` or `reader`) when the policy or pool has a key. See
[database metrics](https://anarchy-io.github.io/anarchy-toolkit/guides/database-providers.html#database-metrics) for
their tags. A connection is released before any metric is recorded, and a failing metric sink never affects the query.

A connection that cannot be opened or prepared is disposed and the original exception propagates; if disposing fails
too, inspect that exception's `Data` for `DbConnectionPool.DisposeFailure`.

## Third-party dependencies

This package brings these libraries, which its name does not announce:

| Library | Why | In the public API? |
|---|---|---|
| [Dapper](https://www.nuget.org/packages/Dapper) | Runs the repositories' SQL and maps results | Yes: `DescriptionEnumTypeHandler<TEnum>` derives from `SqlMapper.TypeHandler<TEnum>` |
| [Polly](https://www.nuget.org/packages/Polly.Core) (`Polly.Core`) | Retries transient database failures | Yes: `DbAsyncRetryPolicyBuilder.Build()` returns a `ResiliencePipeline` |

## Releases

See the [release notes](RELEASE-NOTES.md) for the complete release history.
