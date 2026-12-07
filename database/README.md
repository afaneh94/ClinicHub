# Database scripts

| File | Purpose |
|------|---------|
| `schema.sql` | Full schema generated from the EF Core migrations with `dotnet ef migrations script --idempotent`. Safe to run repeatedly: each migration is guarded by a check against `__EFMigrationsHistory`. |
| `reports.sql` | Reporting layer: a view, an inline table-valued function, a stored procedure and example analytical queries (CTEs and window functions). Idempotent (`CREATE OR ALTER`). |

## Running

The API applies migrations automatically in Development, so usually you only need `reports.sql`:

```bash
# Optional: create the schema without running the API (-I turns QUOTED_IDENTIFIER on, required for the filtered index)
sqlcmd -S "(localdb)\MSSQLLocalDB" -Q "CREATE DATABASE ClinicHubDb"
sqlcmd -S "(localdb)\MSSQLLocalDB" -d ClinicHubDb -I -i database/schema.sql

# Reporting objects + example queries (run after demo data has been seeded by the API)
sqlcmd -S "(localdb)\MSSQLLocalDB" -d ClinicHubDb -I -i database/reports.sql
```

To regenerate `schema.sql` after adding a migration:

```bash
cd backend
dotnet tool restore
dotnet ef migrations script --idempotent --project src/ClinicHub.Api --output ../database/schema.sql
```

## What's in `reports.sql`

| Object | Kind | Description |
|--------|------|-------------|
| `dbo.fn_DotNetDayOfWeek` | scalar function | Day of week numbered like .NET `DayOfWeek` (0 = Sunday), independent of `SET DATEFIRST`. |
| `dbo.vw_AppointmentDetails` | view | One denormalised row per appointment (doctor, specialty, patient, date parts, duration). |
| `dbo.fn_DoctorUtilization(@From, @To)` | inline TVF | Bookable capacity (weekly availability expanded over a tally-table calendar, minus time off) vs. booked minutes per doctor. |
| `dbo.usp_NoShowReport @From, @To, @MinNoShows` | stored procedure | No-show rate per specialty and a ranked list of patients with repeated no-shows (`DENSE_RANK`). |

Example queries at the end of the script: 7-day moving average and running total (`AVG/SUM ... OVER (ROWS ...)`), peak hour per weekday (`ROW_NUMBER` over a CTE), days between visits (`LAG`) and each doctor's share of specialty workload (windowed `SUM` over a partition).

## Notable schema details

- **Double-booking guard** – `UX_Appointments_Doctor_StartTime_Active`: a *filtered* unique index on `(DoctorId, StartTime) WHERE Status <> 'Cancelled'`. Cancelled rows are excluded so a freed slot can be re-booked.
- **Check constraints** – `EndTime > StartTime` on appointments and availability, `SlotMinutes BETWEEN 5 AND 240`, `EndDate >= StartDate` on time off.
- **Enums as strings** – `Users.Role` and `Appointments.Status` are stored as `nvarchar(20)` so ad-hoc SQL and reports stay readable.
- **Times** – appointment times are clinic-local wall-clock values in `datetime2`; `DoctorAvailability` uses `time`, `DoctorTimeOff` uses `date`. Audit columns (`CreatedAtUtc`, `CancelledAtUtc`) are UTC.
- **Refresh tokens** – only the SHA-256 hash is stored (`TokenHash`, unique). Tokens of one login share a `FamilyId`; `ReplacedByTokenId` and `RevocationReason` (`Rotated`, `Logout`, `ReuseDetected`) make rotation and theft detection auditable.
- **Audit trail** – `AuditLog` is append-only: who (`UserId`, role), what (`Action`, `EntityType`, `EntityId`), when (`OccurredAtUtc`), and the request `CorrelationId` to join with logs.
- **Transactional outbox** – `OutboxMessages` is written in the same transaction as the business change. The filtered index `IX_OutboxMessages_Pending` (`WHERE ProcessedAtUtc IS NULL`) keeps polling cheap; a filtered unique `DeduplicationKey` makes the reminder scheduler idempotent. `Notifications` has a unique `(SourceMessageId, UserId)` so a redelivered message cannot notify twice.
- **Waitlist** – `WaitlistEntries` with a filtered unique index allowing one *waiting* entry per patient, doctor and day. `Appointments.RescheduledFromAppointmentId` links a moved appointment to the one it replaced.
