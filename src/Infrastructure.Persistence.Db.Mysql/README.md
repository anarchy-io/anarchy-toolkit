# Anarchy.Toolkit.Infrastructure.Persistence.Db.Mysql

> Part of [Anarchy I/O Toolkit](https://anarchy-io.github.io/anarchy-toolkit/overview/), a .NET developer platform · **Pillar:** [Infrastructure](https://anarchy-io.github.io/anarchy-toolkit/overview/#the-three-pillars) · **Layer:** Infrastructure · [Package catalog](https://anarchy-io.github.io/anarchy-toolkit/packages/)

MySQL adapter for the toolkit's relational persistence layer, using MySqlConnector.

```bash
dotnet add package Anarchy.Toolkit.Infrastructure.Persistence.Db.Mysql
```

- `MysqlDbDialect`, connection pools, unit of work, retry policy and repository bases adapt the shared relational layer to MySQL.
- Register `AppTelemetry` in DI and configure `ModuleMysql` with connection and resilience options factories; `AddMysqlHealthReports()` adds reader and writer checks.
- The unkeyed storage policy uses the writer; use the `reader` key for read-only operations. Port 3306 is the default.
- Named session time zones require populated MySQL time-zone tables. Retry the whole unit of work rather than individual commands inside a transaction.

## When to use it

Use this adapter for a MySQL-backed application that needs the toolkit's relational policies, unit of work and repository bases. The consuming application supplies its schema, migrations and MySQL-specific queries.

## How to use it

1. Register `AppTelemetry` and use `ModuleMysql` with factories for `MysqlConnectionOptions` and `MysqlResilienceOptions`. Obtain hosts and credentials from the environment or a secret provider rather than committing them.
2. Configure reader/writer hosts, database name, command timeout and optional session time zone. The port defaults to 3306 and `MaximumPoolSize` defaults to 100; tune pool size for the database and number of application instances.
3. Implement repositories with the MySQL bases and select the keyed `reader` policy for read-only work. The unkeyed policy uses the writer. Add `AddMysqlHealthReports()` if the host should check both endpoints.
4. Validate the integration against a dedicated MySQL test database using `Testing.Db.Mysql`. If a transaction fails, retry the whole unit of work rather than individual statements inside it.

See the [MySQL usage notes](https://anarchy-io.github.io/anarchy-toolkit/guides/database-providers.html#mysql) and [Testing.Db.Mysql](https://www.nuget.org/packages/Anarchy.Toolkit.Testing.Db.Mysql).

The connection and resilience options expose today's fixed values as settings with the same defaults: `Keepalive` (30 s), `ConnectionIdleTimeout` (60 s) and `AdditionalTransientErrorNumbers`, next to the shared `ConnectionTimeout`, `MinimumPoolSize`, `BackoffBase`, `MaximumBackoff` and `UseJitter`. The module adds its services with `TryAdd` and registers its `IUnitOfWork` keyed `ModuleMysql.UnitOfWorkKey` (`mysql`) as well as unkeyed, so it can run next to another provider; see [several providers in one process](https://anarchy-io.github.io/anarchy-toolkit/guides/database-providers.html#several-providers-in-one-process). Queries record `mysql_resilience_db_policy.execute_async.execution_time` (seconds, tagged `success` and `operation_name`), and query time, retries and pool use are recorded per `writer` and `reader`; see [database metrics](https://anarchy-io.github.io/anarchy-toolkit/guides/database-providers.html#database-metrics).

## Third-party dependencies

This package brings these libraries, which its name does not announce:

| Library | Why | In the public API? |
|---|---|---|
| [Dapper](https://www.nuget.org/packages/Dapper) (through `Infrastructure.Persistence.Db`) | Runs the repositories' SQL and maps results | Yes: through `Infrastructure.Persistence.Db`'s type handlers |
| [Polly](https://www.nuget.org/packages/Polly.Core) (`Polly.Core`, through `Infrastructure.Persistence.Db`) | Retries transient database failures | Yes: through the resilience policy builder |

## Releases

See the [release notes](RELEASE-NOTES.md) for the complete release history.
