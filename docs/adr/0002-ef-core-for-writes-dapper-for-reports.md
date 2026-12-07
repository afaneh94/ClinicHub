# ADR 0002 – EF Core for writes, Dapper for reporting

**Status:** Accepted

## Context

Transactional use cases (booking, cancelling, scheduling) benefit from change tracking, migrations, and mapping
SQL Server constraint violations to domain errors. The admin dashboard is the opposite: several aggregations over
appointments (per-day counts by status, no-show rate, busiest doctors) that are clearer as SQL than as LINQ and
should come back in one round trip.

## Decision

- EF Core 9 owns the schema (migrations, check constraints, filtered indexes) and all writes.
- `Features/Dashboard/GetDashboardStats` uses Dapper with hand-written SQL and `QueryMultiple` through
  `SqlConnectionFactory`. It is the only slice allowed to reference Dapper (architecture test).
- Heavier reporting objects (view, inline TVF, stored procedure, window-function examples) live in
  `database/reports.sql` for ad-hoc use and are not called by the API.

## Consequences

- Reporting SQL can be read, tested in SSMS and tuned (indexes, query plans) without fighting a LINQ translation.
- Two data-access styles to know; the boundary is explicit and small (one slice).
- Dapper queries are not refactor-safe: a column rename needs a manual change. The dashboard has an integration
  test against real SQL Server (`DashboardAndAuditTests`) that catches this.

## Alternatives considered

- **EF Core only** – workable (`GroupBy` translation is decent), but the multi-result query would be several round
  trips and the SQL harder to inspect.
- **Raw SQL through EF (`SqlQuery<T>`)** – used where a single statement must be atomic (outbox claim, ADR 0005);
  for read models with several result sets Dapper is simpler.
