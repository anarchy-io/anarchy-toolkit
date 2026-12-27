# Anarchy.Toolkit.Testing.Db

> Part of [Anarchy I/O Toolkit](https://anarchy-io.github.io/anarchy-toolkit/overview/), a .NET developer platform · **Pillar:** [Infrastructure](https://anarchy-io.github.io/anarchy-toolkit/overview/#the-three-pillars) · **Layer:** Testing kit · [Package catalog](https://anarchy-io.github.io/anarchy-toolkit/packages/)

Provider-agnostic relational database helpers for integration tests.

```bash
dotnet add package Anarchy.Toolkit.Testing.Db
```

- Use `DbTestHelper.RegisterEnumTypeHandler<TEnum>()` to register enum type handlers.
- Use `TruncateTableAsync<TConnection, TDialect>` or `ClearTableAsync` for table cleanup and `DbOptionsMapper` for options mapping.
- `RecordingDbConnection` and `RecordingDbTransaction` provide provider-neutral lifecycle doubles; `TestDbDialect` supplies a generic test dialect; `CallbackForwardingStoragePolicy<TStorage>` forwards a caller-supplied envelope to the real callback without pretending to open a connection.
- Provider-specific fixtures are available in [Testing.Db.Postgres](https://www.nuget.org/packages/Anarchy.Toolkit.Testing.Db.Postgres), [Testing.Db.Oracle](https://www.nuget.org/packages/Anarchy.Toolkit.Testing.Db.Oracle) and [Testing.Db.Mysql](https://www.nuget.org/packages/Anarchy.Toolkit.Testing.Db.Mysql).

## When to use it

Use this package in database integration tests or when building a new provider's test kit. It contains common cleanup and mapping helpers, not a database server, schema migration tool or provider-specific connection setup.

## How to use it

Create a real test database and a provider-specific storage policy, then register any enum handlers before testing Dapper mappings. For cleanup, choose truncation through the dialect or a `DELETE` through `ClearTableAsync`:

```csharp
using Anarchy.Toolkit.Testing.Db.Helpers.Database;

DbTestHelper.RegisterEnumTypeHandler<UserStatus>();
await DbTestHelper.ClearTableAsync<MyConnection>(policy, "users", cancellationToken);
```

Replace `UserStatus`, `MyConnection` and `policy` with your own enum, database connection type and configured policy. Table names are inserted into SQL, so use trusted fixed identifiers, never user input. Cleanup is destructive; use a dedicated test schema and account for foreign keys, identity behavior and tests running concurrently.

## Unit-test connection lifecycle

Use `RecordingDbConnection` when testing code that coordinates opening, transaction creation, commit/rollback and disposal without a database:

```csharp
using Anarchy.Toolkit.Testing.Db.Fake;

var connection = new RecordingDbConnection("test-connection");
connection.Open();
using var transaction = connection.BeginTransaction();
transaction.Commit();

connection.OpenCount.Should().Be(1);
connection.Transactions.Single().IsCommitted.Should().BeTrue();
```

The connection records state and transactions, and allows explicit failure injection through `OpenFailure`, `BeginFailure`, `CommitFailure`, `RollbackFailure`, `TransactionDisposeFailure` and `DisposeFailure`. It does not create commands, execute SQL, enforce an isolation level, roll back data or model provider concurrency. These doubles can test lifecycle coordination, not transactional correctness; use a real database integration test for database guarantees.

`TestDbDialect` provides the `IDbDialect` defaults with a generic `test` name and a test-only transient rule that recognizes `InvalidOperationException`. It does not model any actual provider's error codes or SQL behavior.

`CallbackForwardingStoragePolicy<TStorage>` takes an explicit `StorageConnectionEnvelopeBase<TStorage>` and passes that same envelope and the caller's cancellation token to the operation callback. It does not create connections, transactions or policy behavior. Use it when the operation callback itself is under test; use a real provider policy for connection acquisition, retries, telemetry and transaction integration.

See the [testing conventions](https://anarchy-io.github.io/anarchy-toolkit/conventions/testing.html) and [toolkit overview](https://anarchy-io.github.io/anarchy-toolkit/overview/).

## Third-party dependencies

This package brings these libraries, which its name does not announce:

| Library | Why | In the public API? |
|---|---|---|
| [Dapper](https://www.nuget.org/packages/Dapper) | Registers enum type handlers and runs the cleanup SQL | No |

## Releases

See the [release notes](RELEASE-NOTES.md) for the complete release history.
