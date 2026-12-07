# ADR 0007 – Integration tests against a real SQL Server

**Status:** Accepted

## Context

Several guarantees live in SQL Server, not in C#: the filtered unique index against double booking, the
`UPDLOCK, READPAST` outbox claim, filtered unique indexes for deduplication, `ExecuteUpdate` statements, check
constraints and the Dapper dashboard SQL. The EF Core InMemory provider ignores all of these. The development
machine has too little memory for a SQL Server container per test run.

## Decision

- `tests/ClinicHub.IntegrationTests` hosts the real API with `WebApplicationFactory<Program>` against a real SQL
  Server. The server comes from `TEST_SQL_CONNECTION`; the default is LocalDB. CI points it at a
  `mcr.microsoft.com/mssql/server:2022-latest` service container.
- Each run creates a uniquely named database (`ClinicHub_IT_<guid>`), applies the migrations, and drops it at the
  end. Respawn resets data between tests.
- `TimeProvider` is replaced by a settable fake clock; hosted background services are disabled and tests call the
  outbox dispatcher and reminder scheduler explicitly, so asynchronous behaviour is deterministic.
- Unit tests (`ClinicHub.Tests`) keep using InMemory for fast handler-level rules; anything that depends on SQL
  semantics is covered at the integration level.

## Consequences

- Tests prove the properties that matter in production, e.g. 12 concurrent booking requests produce exactly one
  201, and two concurrent outbox dispatchers process every message exactly once.
- The full integration suite runs in about ten seconds on LocalDB.
- Tests share one database per run, so collections run sequentially (`xunit.runner.json`).
- LocalDB is Windows-only; on Linux/macOS developers set `TEST_SQL_CONNECTION` to any SQL Server.

## Alternatives considered

- **Testcontainers** – the usual choice and a good fit for CI, but it requires Docker with enough memory locally;
  the environment variable keeps that option open without forcing it.
- **SQLite in-memory** – faster, but different SQL dialect, no filtered unique indexes with the same semantics and
  no `READPAST`.
