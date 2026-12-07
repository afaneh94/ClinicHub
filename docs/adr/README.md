# Architecture decision records

Short records of the decisions that shape ClinicHub, in the format *context → decision → consequences →
alternatives considered*. They describe the code as it is; when a decision changes, a new ADR supersedes the old one.

| # | Decision | Status |
|---|----------|--------|
| [0001](0001-vertical-slices.md) | Vertical slices with plain handlers, boundaries enforced by architecture tests | Accepted |
| [0002](0002-ef-core-for-writes-dapper-for-reports.md) | EF Core for writes, Dapper for reporting queries | Accepted |
| [0003](0003-clinic-local-time.md) | Store appointment times as clinic-local wall-clock time | Accepted |
| [0004](0004-double-booking-prevention.md) | Prevent double booking with an application check plus a filtered unique index | Accepted |
| [0005](0005-outbox-and-reminders.md) | Transactional outbox for notifications, reminders and waitlist offers | Accepted |
| [0006](0006-refresh-tokens.md) | Short-lived JWTs with rotating, reuse-detecting refresh tokens | Accepted |
| [0007](0007-integration-tests-on-real-sql-server.md) | Integration tests against a real SQL Server, not a fake provider | Accepted |
