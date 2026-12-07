# ClinicHub

[![CI](https://github.com/afaneh94/ClinicHub/actions/workflows/ci.yml/badge.svg)](https://github.com/afaneh94/ClinicHub/actions/workflows/ci.yml)

**A full-stack clinic appointment booking system** built with ASP.NET Core 9 Minimal APIs (vertical slices), Angular 19 + Angular Material, and SQL Server (EF Core for writes, Dapper for reporting).

Patients find a doctor by specialty, book or reschedule a free slot, and join a waitlist when a day is full; doctors manage their weekly hours, time off and daily agenda; admins manage the clinic, watch the numbers and review an audit trail. Notifications and reminders are delivered asynchronously through a transactional outbox.

![.NET 9](https://img.shields.io/badge/.NET-9.0-512BD4?logo=dotnet)
![EF Core 9](https://img.shields.io/badge/EF%20Core-9-512BD4)
![SQL Server](https://img.shields.io/badge/SQL%20Server-2022%20%2F%20LocalDB-CC2927?logo=microsoftsqlserver)
![Angular 19](https://img.shields.io/badge/Angular-19-DD0031?logo=angular)
![OpenTelemetry](https://img.shields.io/badge/OpenTelemetry-traces%20%2B%20metrics-425CC7?logo=opentelemetry)
![License: MIT](https://img.shields.io/badge/license-MIT-green)

| Patient booking | Admin dashboard |
|---|---|
| ![Booking flow](docs/screenshots/patient-booking.png) | ![Dashboard](docs/screenshots/admin-dashboard.png) |
| **Doctor agenda** | **Audit log** |
| ![Agenda](docs/screenshots/doctor-agenda.png) | ![Audit log](docs/screenshots/admin-audit-log.png) |
| **Notifications (via the outbox)** | **Waitlist** |
| ![Notifications](docs/screenshots/patient-notifications.png) | ![Waitlist](docs/screenshots/patient-waitlist.png) |

> All names, appointments and visit notes in this project are fictional demo data. ClinicHub is a portfolio project, not a certified medical system.

---

## Contents

- [Engineering highlights](#engineering-highlights)
- [Features](#features)
- [Architecture](#architecture)
- [Design decisions & trade-offs](#design-decisions--trade-offs)
- [Testing strategy](#testing-strategy)
- [Observability](#observability)
- [Security & privacy](#security--privacy)
- [API](#api)
- [Running locally](#running-locally)
- [Configuration](#configuration)
- [Project structure](#project-structure)
- [What I'd do next for production](#what-id-do-next-for-production)

## Engineering highlights

- **Correct under concurrency** – double booking is prevented by an application check *and* a filtered unique index; an integration test fires 12 parallel requests at real SQL Server and asserts exactly one `201`. Refresh-token rotation claims the token with a conditional `UPDATE`, so two concurrent refreshes cannot both succeed.
- **Transactional outbox** – booking/cancel/reschedule events, 24-hour reminders and waitlist offers are written in the same transaction as the business change and dispatched by a background worker that claims batches with `UPDLOCK, READPAST` leases, retries with exponential backoff and parks poison messages. Handlers are idempotent.
- **Security** – 15-minute JWTs plus rotating refresh tokens with reuse detection (hash-only storage, family revocation), rate-limited auth endpoints, security headers/CSP, options validated at startup (the API refuses to start without a signing key), and an append-only audit log including every time visit notes are viewed.
- **Observability** – Serilog structured logs (JSON outside Development), correlation IDs end to end (nginx → API → outbox messages → audit entries), OpenTelemetry traces and metrics with custom business counters, liveness/readiness probes.
- **Tested at the right level** – 52 unit tests, 15 architecture tests (NetArchTest enforces slice boundaries), 58 integration tests against real SQL Server with a fake clock and Respawn, 37 Angular unit tests, and a Playwright end-to-end journey.
- **Build hygiene** – .NET analyzers in `Recommended` mode with warnings as errors, Central Package Management, strict TypeScript and ESLint (angular-eslint, typescript-eslint strict, template accessibility rules), GitHub Actions CI with a SQL Server service container, CodeQL and Dependabot.
- **Containerised** – multi-stage, non-root images for the API and the nginx-served SPA, and a compose stack wired with health-check-based startup ordering.
- **Documented decisions** – seven [architecture decision records](docs/adr/README.md).

## Features

**Patients**
- Self-registration; sign-in with transparent token refresh.
- Booking flow: specialty → doctor → date → free slot → confirm (optional reason). Slots are computed server-side from weekly availability minus bookings, time off and the past.
- **Reschedule** to another free slot with the same doctor (atomic: new booking and cancellation in one transaction).
- **Waitlist** for fully booked days: when a slot is released, the longest-waiting patient is notified.
- Upcoming and past appointments; cancel online up to **2 hours** before the start.
- In-app notifications (confirmation, reschedule, cancellation, 24-hour reminder, waitlist offer) in a toolbar bell.

**Doctors**
- Weekly availability windows (day, start/end, slot length) validated for overlaps; time off with a count of affected bookings.
- Daily agenda; record **Completed** / **No-show** with visit notes.

**Admins**
- Dashboard (Dapper): appointments per day by status, no-show rate, busiest doctors, upcoming load.
- Manage specialties and doctors; browse all appointments with filters and paging; cancel on a patient's behalf.
- **Audit log** with action filter and paging: bookings, cancellations, reschedules, outcomes, visit-note views and refresh-token reuse.

## Architecture

```mermaid
flowchart LR
    subgraph Browser
        SPA["Angular 19 SPA<br/>signals · rxResource<br/>refresh-on-401 interceptor"]
    end

    subgraph Edge["web container (nginx, non-root)"]
        NG["Static SPA + /api proxy<br/>CSP · correlation ID"]
    end

    subgraph API["ClinicHub.Api (ASP.NET Core 9)"]
        direction TB
        MW["Pipeline: forwarded headers → correlation ID → request logging →<br/>security headers → ProblemDetails → CORS → rate limiter → JWT auth"]
        subgraph Features["Features (vertical slices, /api/v1)"]
            direction LR
            AUTH[Auth]
            DOC[Doctors · Specialties · Scheduling]
            APPT[Appointments]
            WL[Waitlist]
            NOTIF[Notifications]
            AUD[Audit]
            DASH[Dashboard]
        end
        DOM["Domain<br/>SlotCalculator · BookingPolicy · events"]
        OUTBOX["IOutbox + IAuditTrail<br/>(staged on the DbContext)"]
        subgraph Workers["Background services"]
            DISP["OutboxProcessor<br/>claim · dispatch · retry · park"]
            REM["ReminderJob<br/>24h reminders, deduplicated"]
        end
        EF["EF Core DbContext"]
        DP["Dapper"]
    end

    DB[("SQL Server<br/>business tables · AuditLog<br/>OutboxMessages · Notifications")]
    OTEL["OTLP collector<br/>(optional)"]

    SPA -- "Bearer JWT" --> NG --> MW --> Features
    APPT & WL --> OUTBOX
    AUTH & DOC & APPT & WL & NOTIF & AUD --> EF --> DB
    OUTBOX --> EF
    DOC & APPT --> DOM
    DASH --> DP --> DB
    REM -- "enqueue" --> EF
    DISP -- "claim (UPDLOCK, READPAST)" --> DB
    DISP -- "handlers" --> NOTIF
    API -. "traces + metrics" .-> OTEL
```

Each feature folder owns its use cases: one file per use case with request/response records, validator and a sealed `Handler`, plus an `XxxEndpoints.cs` route group. Handlers are registered by reflection and injected straight into Minimal API endpoints – no mediator. Cross-cutting code lives in `Common/`, entities and pure logic in `Domain/`, persistence in `Data/`. Slices never reference each other; they communicate through domain events in the outbox (e.g. `Appointments` publishes `AppointmentCancelled`, `Notifications` handles it). The architecture tests fail the build if that rule is broken.

```csharp
public static class BookAppointment
{
    public sealed record Request(int DoctorId, DateTime StartTime, string? Reason);
    public sealed class Validator : AbstractValidator<Request> { ... }
    public sealed class Handler(ClinicHubDbContext db, SlotBooking booking, IOutbox outbox, IAuditTrail audit, ...) : IHandler
    {
        public async Task<AppointmentDto> HandleAsync(int patientId, Request request, CancellationToken ct) { ... }
    }
}
```

### Data model

```mermaid
erDiagram
    Users ||--o| Doctors : "has profile"
    Specialties ||--o{ Doctors : groups
    Doctors ||--o{ DoctorAvailability : works
    Doctors ||--o{ DoctorTimeOff : blocks
    Doctors ||--o{ Appointments : sees
    Users ||--o{ Appointments : books
    Appointments |o--o| Appointments : "rescheduled from"
    Users ||--o{ WaitlistEntries : waits
    Doctors ||--o{ WaitlistEntries : "for"
    Users ||--o{ RefreshTokens : "signs in"
    Users ||--o{ Notifications : receives
    OutboxMessages ||--o{ Notifications : "produces (idempotent)"

    Appointments {
        int Id PK
        int DoctorId FK
        int PatientId FK
        datetime2 StartTime "clinic-local"
        nvarchar Status "Scheduled | Completed | Cancelled | NoShow"
        int RescheduledFromAppointmentId FK
    }
    WaitlistEntries {
        int Id PK
        date Date
        nvarchar Status "Waiting | Notified | Removed"
    }
    RefreshTokens {
        bigint Id PK
        varchar TokenHash UK "SHA-256"
        uniqueidentifier FamilyId
        nvarchar RevocationReason
    }
    OutboxMessages {
        bigint Id PK
        nvarchar Type
        nvarchar DeduplicationKey UK
        int Attempts
        datetime2 LockedUntilUtc
        datetime2 ProcessedAtUtc
    }
    AuditLog {
        bigint Id PK
        nvarchar Action
        nvarchar EntityType
        nvarchar CorrelationId
    }
```

Key constraints: `UX_Appointments_Doctor_StartTime_Active` (filtered unique index against double booking), filtered unique indexes for one *waiting* waitlist entry per patient/doctor/day, reminder deduplication keys and notification idempotency. Details in [database/README.md](database/README.md).

## Design decisions & trade-offs

Each decision has an ADR with context, consequences and the alternatives that were rejected:

| Decision | Trade-off accepted | ADR |
|----------|-------------------|-----|
| Vertical slices, no mediator, boundaries enforced by tests | Some duplication between slices in exchange for independent, single-file use cases | [0001](docs/adr/0001-vertical-slices.md) |
| EF Core for writes, Dapper for the dashboard | Two data-access styles; Dapper SQL is covered by integration tests instead of the compiler | [0002](docs/adr/0002-ef-core-for-writes-dapper-for-reports.md) |
| Appointment times stored as clinic-local wall-clock time | Simple and DST-proof for one clinic; multi-site would need a per-location time zone | [0003](docs/adr/0003-clinic-local-time.md) |
| Double booking: application check + filtered unique index | One extra index; partial overlaps (only possible after slot-length changes) rely on the application check | [0004](docs/adr/0004-double-booking-prevention.md) |
| Transactional outbox polled from SQL Server | Notifications are eventually consistent (seconds); the database doubles as a queue, fine at clinic scale | [0005](docs/adr/0005-outbox-and-reminders.md) |
| Short-lived JWT + rotating refresh tokens with reuse detection | Tokens live in `localStorage` (XSS exposure, mitigated by CSP); an httpOnly-cookie BFF is the stronger option | [0006](docs/adr/0006-refresh-tokens.md) |
| Integration tests on real SQL Server (LocalDB / service container) | Slower than InMemory and Windows-only by default; proves index, locking and SQL behaviour that fakes cannot | [0007](docs/adr/0007-integration-tests-on-real-sql-server.md) |

A few smaller choices worth calling out:

- **Transaction replay guard** – SQL Server's retrying execution strategy replays the whole delegate after a transient failure. For use cases with several `SaveChanges` calls the change tracker would already contain the failed attempt, so `InTransactionAsync` refuses to replay and returns `503` instead (the transaction was rolled back, the client can retry safely).
- **Slot calculation is a pure function** (`Domain/Scheduling/SlotCalculator`): windows split into slots, minus time off, overlapping bookings and the past. It has no dependencies, so its edge cases are unit-tested exhaustively.
- **Errors** are typed exceptions mapped to RFC 7807 `ProblemDetails` with `traceId` and `instance`; validation runs in an endpoint filter (FluentValidation).
- **One clock** – `IClinicClock` wraps an injected `TimeProvider`; JWT lifetime validation uses the same `TimeProvider`, so integration tests can move time and watch tokens expire.

## Testing strategy

| Layer | Project | Count | What it proves | How to run |
|-------|---------|-------|----------------|------------|
| Unit | `backend/tests/ClinicHub.Tests` | 52 | Slot calculation edge cases, cancellation/outcome rules, booking/cancel/reschedule handlers (InMemory provider), validators, audit and outbox staging | `dotnet test backend/tests/ClinicHub.Tests` |
| Architecture | `backend/tests/ClinicHub.ArchitectureTests` | 15 | No cross-slice references; `Domain` free of EF/ASP.NET/Dapper; `Common`/`Data` independent of `Features`; handler conventions; Dapper only in the dashboard | `dotnet test backend/tests/ClinicHub.ArchitectureTests` |
| Integration | `backend/tests/ClinicHub.IntegrationTests` | 58 | Real HTTP pipeline + real SQL Server: auth and refresh rotation/reuse, role authorization, slots, booking incl. **12 concurrent requests → exactly one 201**, cancel cut-offs, outcomes, reschedule + waitlist promotion, outbox retry/parking/concurrent dispatchers, reminder deduplication, Dapper dashboard, audit log, health, versioning, ProblemDetails, correlation IDs, security headers | `dotnet test backend/tests/ClinicHub.IntegrationTests` |
| Frontend unit | `frontend/src/**/*.spec.ts` (Karma + Jasmine) | 37 | Auth service (single in-flight refresh), interceptor (refresh once, replay queued requests, sign-out on rejected refresh), guards, API client, booking stepper (slots, 409 conflict, waitlist), notifications bell, login form | `cd frontend && npm test -- --watch=false --browsers=ChromeHeadless` |
| End-to-end | `frontend/e2e` (Playwright) | 1 journey | A new patient registers, books the first free slot, reschedules it and cancels it in a real browser against the real stack | see [frontend/README.md](frontend/README.md#tests) |

Integration tests use `WebApplicationFactory` against the server in `TEST_SQL_CONNECTION` (default `(localdb)\MSSQLLocalDB`). Each run creates a uniquely named database, migrates it, resets data between tests with Respawn and drops it at the end. Background workers are disabled and tests drive the outbox dispatcher and reminder scheduler with a settable fake `TimeProvider`, which makes asynchronous behaviour deterministic. CI runs the same tests against a `mcr.microsoft.com/mssql/server:2022-latest` service container.

```bash
cd backend && dotnet test                                    # unit + architecture + integration (LocalDB)
TEST_SQL_CONNECTION="Server=localhost,1433;User Id=sa;Password=...;TrustServerCertificate=True" dotnet test   # any SQL Server
cd frontend && npm run lint && npm run test:ci && npm run build
```

## Observability

- **Logs** – Serilog. Human-readable console output in Development, compact JSON elsewhere (or with `Logging:Json=true`). One summary line per request (`UseSerilogRequestLogging`) enriched with the correlation ID; unexpected exceptions are logged once, with stack trace, by the global exception handler; expected failures (404, 409, 422) at Information level. Notification logs contain ids only, never message content or visit notes.
- **Correlation IDs** – `X-Correlation-ID` is accepted (validated: ≤ 64 safe characters) or generated from the trace id, echoed on every response, pushed into the log scope, stored on outbox messages and audit entries, and restored when the outbox dispatches the message – so one booking can be followed from the HTTP request to the notification it produced. nginx forwards the caller's ID or creates one.
- **Traces and metrics** – OpenTelemetry with ASP.NET Core, HttpClient and SqlClient instrumentation plus a `ClinicHub` activity source (outbox dispatch spans). Business metrics on the `ClinicHub` meter: `clinichub.appointments.booked`, `.cancelled{cancelled_by}`, `.rescheduled`, `clinichub.waitlist.joined`, `clinichub.booking.conflicts{detected_by}`, `clinichub.outbox.processed{type}`, `clinichub.outbox.failed{type,parked}`, `clinichub.notifications.sent{kind}`. The OTLP exporter is enabled only when `OTEL_EXPORTER_OTLP_ENDPOINT` is set, so local runs have no collector dependency.
- **Health** – `/health/live` (process is up, no dependencies) and `/health/ready` (database reachable). Docker health checks and compose `depends_on` use readiness.

## Security & privacy

ClinicHub handles (fictional) patient data, so it is built as if it were real:

- **Authentication** – JWT access tokens valid 15 minutes; opaque refresh tokens valid 7 days, stored only as SHA-256 hashes, rotated on every use, with reuse detection that revokes the whole session family and writes an audit entry. Logout revokes the family. See [ADR 0006](docs/adr/0006-refresh-tokens.md).
- **Authorization** – role policies on every non-public endpoint (only specialty and doctor listings are anonymous); patients can only see and change their own appointments, waitlist entries and notifications (other patients' records return 404 to avoid leaking existence). The admin appointment list omits visit notes; doctors' reads of notes are audited.
- **Audit trail** – append-only `AuditLog` for bookings, cancellations, reschedules, outcomes, **visit-note views** (who opened which record) and token reuse, with correlation IDs; admin-only, paginated.
- **Abuse protection** – fixed-window rate limiting per client IP on register/login/refresh (429 + `Retry-After`); forwarded headers are trusted only from configured proxy networks so clients cannot spoof their IP.
- **Headers** – `nosniff`, `X-Frame-Options: DENY`, `Referrer-Policy: no-referrer`, `Permissions-Policy`, COOP/CORP, a restrictive CSP and `Cache-Control: no-store` on API responses; HSTS outside Development; no `Server` header. nginx adds a CSP for the SPA.
- **Configuration** – options are validated at startup (`ValidateOnStart`); outside Development the API refuses to start without a real signing key. No secrets are committed: `appsettings.json` has an empty key, Development uses an obvious placeholder, compose reads `JWT_SIGNING_KEY` / `MSSQL_SA_PASSWORD` from the environment.
- **Containers** run as non-root users.

This is a demo: it has not been through a security review, penetration test or any regulatory assessment, and it must not be used with real medical data.

## API

All business endpoints are versioned under **`/api/v1`** (URL segment versioning with Asp.Versioning; responses carry `api-supported-versions`). Interactive docs in Development: **http://localhost:5103/swagger** (click *Authorize* and paste an `accessToken`).

| Method | Route | Role | Description |
|--------|-------|------|-------------|
| `POST` | `/api/v1/auth/register` | anonymous, rate limited | Register a patient; returns access + refresh token |
| `POST` | `/api/v1/auth/login` | anonymous, rate limited | Sign in; returns access + refresh token |
| `POST` | `/api/v1/auth/refresh` | anonymous, rate limited | Rotate the refresh token (reuse revokes the session) |
| `POST` | `/api/v1/auth/logout` | anonymous | Revoke the session's refresh tokens |
| `GET` | `/api/v1/auth/me` | signed in | Current user |
| `GET` | `/api/v1/specialties` | anonymous | Specialties with active doctor counts |
| `POST` `PUT` `DELETE` | `/api/v1/specialties[/{id}]` | Admin | Manage specialties |
| `GET` | `/api/v1/doctors?specialtyId=&includeInactive=` | anonymous | List doctors |
| `GET` | `/api/v1/doctors/{id}` | anonymous | Doctor details |
| `GET` | `/api/v1/doctors/{id}/slots?date=yyyy-MM-dd` | signed in | Free slots for a date |
| `POST` `PUT` | `/api/v1/doctors[/{id}]` | Admin | Create (with login) / update doctors |
| `GET` `PUT` | `/api/v1/schedule/availability` | Doctor | My weekly availability |
| `GET` `POST` `DELETE` | `/api/v1/schedule/time-off[/{id}]` | Doctor | My time off |
| `POST` | `/api/v1/appointments` | Patient | Book (201, **409** taken, 422 not a valid slot) |
| `GET` | `/api/v1/appointments/mine?scope=Upcoming\|Past` | Patient | My appointments |
| `POST` | `/api/v1/appointments/{id}/reschedule` | Patient | Move to another free slot with the same doctor |
| `POST` | `/api/v1/appointments/{id}/cancel` | Patient, Admin | Cancel (patients: > 2 h before start) |
| `GET` | `/api/v1/appointments/agenda?date=` | Doctor | My agenda for a day (audited: visit notes viewed) |
| `PATCH` | `/api/v1/appointments/{id}/outcome` | Doctor | Completed / NoShow + visit notes |
| `GET` | `/api/v1/appointments?from=&to=&doctorId=&status=&page=&pageSize=` | Admin | All appointments, filtered and paged |
| `POST` | `/api/v1/waitlist` | Patient | Join the waitlist for a doctor and day |
| `GET` | `/api/v1/waitlist/mine` | Patient | My waitlist entries |
| `DELETE` | `/api/v1/waitlist/{id}` | Patient | Leave the waitlist |
| `GET` | `/api/v1/notifications` | signed in | My notifications + unread count |
| `POST` | `/api/v1/notifications/{id}/read`, `/read-all` | signed in | Mark read |
| `GET` | `/api/v1/audit?action=&userId=&from=&to=&page=&pageSize=` | Admin | Audit log, newest first |
| `GET` | `/api/v1/dashboard/stats?from=&to=` | Admin | Dashboard statistics (Dapper) |
| `GET` | `/health/live`, `/health/ready` | anonymous | Liveness / readiness |

Every error is `application/problem+json` with `traceId`: 400 validation (`errors` dictionary), 401/403, 404, 409 conflicts (slot taken, duplicates), 422 business rules (past booking, invalid slot, cancellation cut-off), 429 rate limited, 503 transient database failure (safe to retry).

## Running locally

**Prerequisites:** .NET SDK 9, SQL Server LocalDB (or any SQL Server), Node.js 18.19+ / 20+.

```bash
# API – migrates and seeds demo data on first start in Development
cd backend
dotnet run --project src/ClinicHub.Api --launch-profile http     # http://localhost:5103/swagger

# Frontend
cd frontend
npm install
npm start                                                         # http://localhost:4203
```

Demo data is generated relative to today: 4 specialties (three staffed by one doctor each), 5 patients and a few hundred appointments over the past four weeks and the next two. Demo accounts (Development only; the login page has one-click buttons):

| Role | Email | Password |
|------|-------|----------|
| Admin | `admin@clinichub.dev` | `Admin123!` |
| Doctor (Cardiology / Dermatology / Pediatrics) | `doctor1@` / `doctor2@` / `doctor3@clinichub.dev` | `Doctor123!` |
| Patient | `patient@clinichub.dev` | `Patient123!` |

**Docker Compose** (needs about 2 GB of free RAM for SQL Server):

```bash
docker compose up --build        # app http://localhost:8080 · API http://localhost:5103/swagger
```

The compose file builds both images, waits for SQL Server and the API to report healthy, and uses demo-only defaults that can be overridden with `JWT_SIGNING_KEY` and `MSSQL_SA_PASSWORD`. To build the images alone: `docker build -f backend/Dockerfile -t clinichub-api .` and `docker build -t clinichub-web frontend`.

**Database scripts** – `database/schema.sql` (idempotent, generated from the migrations) and `database/reports.sql` (view, TVF, stored procedure, window-function examples); run with `sqlcmd -I`. See [database/README.md](database/README.md).

## Configuration

| Setting | Default | Notes |
|---------|---------|-------|
| `ConnectionStrings:ClinicHub` | LocalDB `ClinicHubDb` | |
| `Jwt:SigningKey` | *(empty)* | **Required**, ≥ 32 chars. Use user-secrets or `Jwt__SigningKey`. |
| `Jwt:AccessTokenMinutes` / `Jwt:RefreshTokenDays` | `15` / `7` | |
| `Clinic:TimeZoneId` / `Clinic:CancellationCutoffHours` | `Europe/London` / `2` | Validated at startup |
| `Cors:AllowedOrigins` | `http://localhost:4203` | Not needed behind the nginx proxy |
| `RateLimiting:AuthPermitLimit` / `AuthWindowSeconds` | `10` / `60` | Per client IP |
| `ForwardedHeaders:KnownNetworks` | *(none)* | CIDRs of trusted reverse proxies |
| `Outbox:Enabled` / `PollIntervalSeconds` / `BatchSize` / `MaxAttempts` | `true` / `5` / `20` / `5` | Plus `LeaseSeconds`, `RetryBaseDelaySeconds` |
| `Reminders:Enabled` / `LeadHours` / `IntervalMinutes` | `true` / `24` / `5` | |
| `Database:MigrateOnStartup` / `SeedDemoData` | `false` (`true` in Development) | |
| `Logging:Json` | `false` in Development, `true` elsewhere | |
| `OTEL_EXPORTER_OTLP_ENDPOINT` | *(unset)* | Enables the OTLP exporter |

## Project structure

```
ClinicHub/
├── .github/                       CI (build, tests, SQL Server service container, Docker), CodeQL, Dependabot
├── backend/
│   ├── Directory.Build.props      net9.0, nullable, analyzers (Recommended), warnings as errors
│   ├── Directory.Packages.props   Central Package Management
│   ├── Dockerfile                 multi-stage, non-root, readiness HEALTHCHECK
│   ├── src/ClinicHub.Api/
│   │   ├── Program.cs             composition root and middleware pipeline
│   │   ├── Common/                Auth, Auditing, Errors, Health, Http (versioning), Messaging (outbox),
│   │   │                          Notifications, Observability, OpenApi, Persistence, Scheduling, Security, Time, Validation
│   │   ├── Domain/                entities, domain events, Scheduling (SlotCalculator, BookingPolicy)
│   │   ├── Data/                  DbContext, configurations, migrations, seeder, Dapper connection factory
│   │   └── Features/              Appointments, Audit, Auth, Dashboard, Doctors, Notifications,
│   │                              Reminders, Scheduling, Specialties, Waitlist
│   └── tests/                     ClinicHub.Tests (unit), ClinicHub.ArchitectureTests, ClinicHub.IntegrationTests
├── frontend/                      Angular 19 app, Karma specs, Playwright e2e, Dockerfile + nginx.conf
├── database/                      schema.sql, reports.sql
├── docs/adr/                      architecture decision records
├── docs/screenshots/
└── docker-compose.yml
```

## What I'd do next for production

Honest gaps, roughly in priority order:

- **Real notification channels** – notifications are simulated (stored in-app and logged). An email/SMS sender behind `INotificationSender`, with templates, opt-outs and delivery status, is the obvious next step; the outbox already gives at-least-once delivery.
- **Token storage** – move refresh tokens to an httpOnly, SameSite cookie through a backend-for-frontend (plus CSRF protection) instead of `localStorage`; add account lockout, email verification and password reset.
- **Secrets and data protection** – signing keys and connection strings from a vault (Key Vault / Secrets Manager) with rotation; encryption at rest for visit notes; data retention and deletion policies for patient data.
- **Operations** – parked outbox messages need an admin view and a replay action; dashboards and alerts on the business metrics (booking conflicts, outbox failures); log shipping. Relay the outbox to a broker if volume grows.
- **Scale-out** – the rate limiter is in-memory per instance; a distributed limiter (or the gateway) would be needed behind a load balancer. The outbox and reminder jobs are already safe to run on several instances.
- **Multi-site** – per-location time zones (see ADR 0003) and per-clinic configuration.
- **Testing** – broaden Playwright coverage (doctor and admin journeys) and run it in CI against the compose stack; add load tests for the booking hot path.
- **Deployment** – image publishing, environment promotion and database migrations as a separate deployment step rather than on startup.

## License

[MIT](LICENSE) © Hussein Afaneh
