# ClinicHub

**A full-stack clinic appointment booking system** built with ASP.NET Core 9 Minimal APIs (vertical slices), Angular 19 + Angular Material, and SQL Server (EF Core for writes, Dapper for reporting).

Patients find a doctor by specialty and book a free slot; doctors manage their weekly hours, time off and daily agenda; admins manage the clinic and watch the numbers.

![.NET 9](https://img.shields.io/badge/.NET-9.0-512BD4?logo=dotnet)
![ASP.NET Core](https://img.shields.io/badge/ASP.NET%20Core-Minimal%20APIs-512BD4)
![EF Core 9](https://img.shields.io/badge/EF%20Core-9-512BD4)
![Dapper](https://img.shields.io/badge/Dapper-reporting-6E4C13)
![SQL Server](https://img.shields.io/badge/SQL%20Server-2022%20%2F%20LocalDB-CC2927?logo=microsoftsqlserver)
![Angular 19](https://img.shields.io/badge/Angular-19-DD0031?logo=angular)
![Angular Material](https://img.shields.io/badge/Angular%20Material-19-3F51B5)
![xUnit](https://img.shields.io/badge/tests-xUnit-5E2B97)
![License: MIT](https://img.shields.io/badge/license-MIT-green)

| Patient booking | Admin dashboard |
|---|---|
| ![Booking flow](docs/screenshots/patient-booking.png) | ![Dashboard](docs/screenshots/admin-dashboard.png) |
| **Doctor agenda** | **Doctor schedule** |
| ![Agenda](docs/screenshots/doctor-agenda.png) | ![Schedule](docs/screenshots/doctor-schedule.png) |

> All names and data in this project are fictional demo data.

---

## Contents

- [Features](#features)
- [Tech stack](#tech-stack)
- [Architecture](#architecture)
- [Data model](#data-model)
- [API](#api)
- [Running locally](#running-locally)
- [Demo accounts](#demo-accounts)
- [Project structure](#project-structure)
- [Design decisions](#design-decisions)
- [Testing](#testing)
- [Configuration and secrets](#configuration-and-secrets)
- [Possible next steps](#possible-next-steps)

## Features

**Patients**
- Self-registration and JWT login.
- Booking flow: specialty → doctor → date picker → free slot chips → confirm (with optional reason).
- Slots are computed server-side from the doctor's weekly availability minus booked appointments, blocked dates and anything already in the past.
- Upcoming and past appointments; cancel online up to **2 hours** before the start time.

**Doctors**
- Weekly availability: any number of windows per day (day of week, start/end time, slot length in minutes), validated for overlaps.
- Time off / blocked date ranges (the response tells the doctor how many existing bookings fall inside the new block).
- Daily agenda with day navigation; mark visits **Completed** or **No-show** and add visit notes.

**Admins**
- Dashboard: appointments per day by status (stacked chart with tooltip and table view), no-show rate, busiest doctors, upcoming load.
- Manage specialties and doctors (creating a doctor creates their login account).
- All appointments with date / doctor / status filters and server-side paging; cancel on behalf of patients.

**Cross-cutting**
- Role-based authorization on every endpoint (`Admin`, `Doctor`, `Patient`), Angular route guards per role area, role-specific navigation.
- Double-booking prevention at two levels (application check + filtered unique index → HTTP 409).
- Consistent RFC 7807 `ProblemDetails` errors, FluentValidation, Swagger with JWT support, `/health` with a database check.

## Tech stack

| Layer | Technology |
|-------|------------|
| API | ASP.NET Core 9 Minimal APIs (`MapGroup`), vertical-slice feature folders, plain handler classes (no mediator) |
| Validation | FluentValidation via a generic endpoint filter |
| Data (writes) | EF Core 9 + SQL Server, migrations, check constraints, filtered unique index |
| Data (reads/reports) | Dapper with hand-written SQL (`QueryMultiple`) |
| Auth | JWT bearer tokens, PBKDF2 password hashing (ASP.NET Core Identity's `PasswordHasher`) |
| Errors | `IExceptionHandler` → `ProblemDetails` |
| Docs / ops | Swashbuckle (Swagger UI with bearer auth), health checks, Docker Compose |
| Frontend | Angular 19 standalone components, signals, `rxResource`, functional interceptors/guards, lazy-loaded role areas |
| UI | Angular Material 19 (M3 theme): stepper, datepicker, chips, tables, paginator, dialogs |
| Tests | xUnit, EF Core InMemory provider for handler tests |
| SQL | T-SQL view, inline TVF, stored procedure, CTEs, window functions |

## Architecture

```mermaid
flowchart LR
    subgraph Browser
        A["Angular 19 SPA<br/>Material UI, signals"]
    end

    subgraph API["ClinicHub.Api (ASP.NET Core 9)"]
        direction TB
        MW["Middleware<br/>ExceptionHandler → ProblemDetails<br/>CORS · JWT auth · Authorization"]
        subgraph Features["Features (vertical slices)"]
            F1[Auth]
            F2[Specialties]
            F3[Doctors + Slots]
            F4[Scheduling]
            F5[Appointments]
            F6[Dashboard]
        end
        SC["SlotCalculator<br/>(pure, unit-tested)"]
        EF["EF Core DbContext"]
        DP["Dapper<br/>IDbConnectionFactory"]
    end

    DB[("SQL Server<br/>ClinicHubDb")]

    A -- "HTTPS + Bearer JWT<br/>/api/*" --> MW --> Features
    F3 --> SC
    F5 --> SC
    F1 & F2 & F3 & F4 & F5 --> EF --> DB
    F6 --> DP --> DB
```

Each feature folder owns everything for its use cases: the endpoint mapping (`XxxEndpoints.cs`) and one file per use case containing the request/response records, the validator and the handler:

```csharp
public static class BookAppointment
{
    public sealed record Request(int DoctorId, DateTime StartTime, string? Reason);
    public sealed class Validator : AbstractValidator<Request> { ... }
    public sealed class Handler(ClinicHubDbContext db, SlotAvailabilityService slots, IClinicClock clock) : IHandler
    {
        public async Task<AppointmentDto> HandleAsync(int patientId, Request request, CancellationToken ct) { ... }
    }
}
```

Handlers implementing the `IHandler` marker are discovered by reflection and registered as scoped services; endpoints inject them directly. Shared infrastructure (auth, errors, clock, validation filter) lives in `Common/`, the EF model in `Domain/` and `Data/`.

## Data model

```mermaid
erDiagram
    Users ||--o| Doctors : "has profile (Doctor role)"
    Specialties ||--o{ Doctors : groups
    Doctors ||--o{ DoctorAvailability : "works"
    Doctors ||--o{ DoctorTimeOff : "blocks"
    Doctors ||--o{ Appointments : "sees"
    Users ||--o{ Appointments : "books (Patient role)"

    Users {
        int Id PK
        nvarchar Email UK
        nvarchar PasswordHash
        nvarchar FullName
        nvarchar PhoneNumber
        nvarchar Role "Admin | Doctor | Patient"
        datetime2 CreatedAtUtc
    }
    Specialties {
        int Id PK
        nvarchar Name UK
        nvarchar Description
    }
    Doctors {
        int Id PK
        int UserId FK, UK
        int SpecialtyId FK
        nvarchar Bio
        bit IsActive
    }
    DoctorAvailability {
        int Id PK
        int DoctorId FK
        tinyint DayOfWeek "0 = Sunday"
        time StartTime
        time EndTime
        int SlotMinutes "5..240"
    }
    DoctorTimeOff {
        int Id PK
        int DoctorId FK
        date StartDate
        date EndDate
        nvarchar Reason
    }
    Appointments {
        int Id PK
        int DoctorId FK
        int PatientId FK
        datetime2 StartTime "clinic-local"
        datetime2 EndTime "clinic-local"
        nvarchar Status "Scheduled | Completed | Cancelled | NoShow"
        nvarchar Reason
        nvarchar VisitNotes
        datetime2 CreatedAtUtc
        datetime2 CancelledAtUtc
    }
```

`Appointments` has the filtered unique index `UX_Appointments_Doctor_StartTime_Active` on `(DoctorId, StartTime) WHERE Status <> 'Cancelled'`. See [database/README.md](database/README.md) for constraints and the reporting objects.

## API

Base URL `http://localhost:5103`. Interactive docs: **http://localhost:5103/swagger** (click *Authorize* and paste the `accessToken` from `/api/auth/login`).

| Method | Route | Role | Description |
|--------|-------|------|-------------|
| `POST` | `/api/auth/register` | anonymous | Register a patient account, returns a JWT |
| `POST` | `/api/auth/login` | anonymous | Log in, returns a JWT + user info |
| `GET` | `/api/auth/me` | any signed-in | Current user |
| `GET` | `/api/specialties` | anonymous | List specialties with active doctor counts |
| `POST` | `/api/specialties` | Admin | Create specialty |
| `PUT` | `/api/specialties/{id}` | Admin | Update specialty |
| `DELETE` | `/api/specialties/{id}` | Admin | Delete specialty (409 if doctors assigned) |
| `GET` | `/api/doctors?specialtyId=&includeInactive=` | anonymous | List doctors |
| `GET` | `/api/doctors/{id}` | anonymous | Doctor details |
| `GET` | `/api/doctors/{id}/slots?date=yyyy-MM-dd` | any signed-in | Free slots for a date |
| `POST` | `/api/doctors` | Admin | Create doctor (user account + profile) |
| `PUT` | `/api/doctors/{id}` | Admin | Update doctor / activate / deactivate |
| `GET` | `/api/schedule/availability` | Doctor | My weekly availability |
| `PUT` | `/api/schedule/availability` | Doctor | Replace my weekly availability |
| `GET` | `/api/schedule/time-off` | Doctor | My current and upcoming time off |
| `POST` | `/api/schedule/time-off` | Doctor | Block a date range |
| `DELETE` | `/api/schedule/time-off/{id}` | Doctor | Remove a block |
| `POST` | `/api/appointments` | Patient | Book (201, **409** if taken, 422 if not a valid slot) |
| `GET` | `/api/appointments/mine?scope=Upcoming\|Past` | Patient | My appointments |
| `POST` | `/api/appointments/{id}/cancel` | Patient, Admin | Cancel (patients: > 2 h before start) |
| `GET` | `/api/appointments/agenda?date=` | Doctor | My agenda for a day |
| `PATCH` | `/api/appointments/{id}/outcome` | Doctor | Mark Completed / NoShow + visit notes |
| `GET` | `/api/appointments?from=&to=&doctorId=&status=&page=&pageSize=` | Admin | All appointments, filtered and paged |
| `GET` | `/api/dashboard/stats?from=&to=` | Admin | Dashboard statistics (Dapper) |
| `GET` | `/health` | anonymous | Health report incl. database check |

**Error format** – every error is `application/problem+json`:

| Status | When |
|--------|------|
| 400 | Request validation failed (`errors` dictionary from FluentValidation) |
| 401 / 403 | Missing/invalid token, or wrong role |
| 404 | Resource not found (also used for other patients' appointments, to avoid leaking their existence) |
| 409 | Conflict: slot already booked, duplicate email/specialty |
| 422 | Business rule violated: booking in the past, not a valid slot, cancelling inside the 2-hour window |

## Running locally

### Prerequisites

- .NET SDK 9
- SQL Server LocalDB (installed with Visual Studio) **or** Docker
- Node.js 18.19+ / 20+ and npm

### 1. Database and API

```bash
cd backend
dotnet tool restore                                   # restores the local dotnet-ef tool
dotnet ef database update --project src/ClinicHub.Api # optional: the API also migrates on startup in Development
dotnet run --project src/ClinicHub.Api --launch-profile http
```

- API: http://localhost:5103 – Swagger: http://localhost:5103/swagger – Health: http://localhost:5103/health
- On first start in Development the database is migrated and **demo data is seeded** (specialties, 3 doctors with schedules, 5 patients and a few hundred appointments spread over the past four weeks and the next two, generated relative to today).
- Default connection string: `Server=(localdb)\MSSQLLocalDB;Database=ClinicHubDb;Trusted_Connection=True;TrustServerCertificate=True`. Override with the `ConnectionStrings__ClinicHub` environment variable.

### 2. Frontend

```bash
cd frontend
npm install
npm start            # http://localhost:4203
```

The API base URL is configured in `frontend/src/environments/environment.ts` (`http://localhost:5103/api`); CORS on the API allows `http://localhost:4203`.

### 3. Tests

```bash
cd backend
dotnet test
```

### Alternative: Docker Compose

```bash
docker compose up --build     # SQL Server 2022 + API on http://localhost:5103
```

Then run the frontend with `npm start` as above. The compose file uses throwaway dev credentials; it is meant for local demos only.

### Optional: reporting SQL

```bash
sqlcmd -S "(localdb)\MSSQLLocalDB" -d ClinicHubDb -I -i database/reports.sql
```

## Demo accounts

Seeded automatically in Development:

| Role | Email | Password |
|------|-------|----------|
| Admin | `admin@clinichub.dev` | `Admin123!` |
| Doctor (Cardiology) | `doctor1@clinichub.dev` | `Doctor123!` |
| Doctor (Dermatology) | `doctor2@clinichub.dev` | `Doctor123!` |
| Doctor (Pediatrics) | `doctor3@clinichub.dev` | `Doctor123!` |
| Patient | `patient@clinichub.dev` | `Patient123!` |

The login page has one-click buttons that fill in the patient, doctor and admin accounts.

## Project structure

```
ClinicHub/
├── backend/
│   ├── ClinicHub.sln
│   ├── Dockerfile
│   ├── .config/dotnet-tools.json         local dotnet-ef tool
│   ├── src/ClinicHub.Api/
│   │   ├── Program.cs                    composition root
│   │   ├── Common/                       Auth (JWT, password hashing, claims), Errors (exceptions,
│   │   │                                 GlobalExceptionHandler), Validation filter, ClinicClock,
│   │   │                                 handler registration, Swagger setup, health writer
│   │   ├── Domain/                       entities and enums
│   │   ├── Data/                         DbContext, configurations, migrations, seeder, Dapper connection factory
│   │   └── Features/
│   │       ├── Auth/                     Register, Login, GetCurrentUser, AuthEndpoints
│   │       ├── Specialties/              CRUD
│   │       ├── Doctors/                  List/Get/Create/Update, GetAvailableSlots
│   │       ├── Scheduling/               SlotCalculator, SlotAvailabilityService, availability, time off
│   │       ├── Appointments/             Book, Cancel, Mine, Agenda, RecordOutcome, List, AppointmentRules
│   │       └── Dashboard/                GetDashboardStats (Dapper)
│   └── tests/ClinicHub.Tests/            xUnit: slot calculation, rules, booking/cancel handlers, validators
├── frontend/                             Angular 19 app (see frontend/README.md)
├── database/
│   ├── schema.sql                        idempotent script generated from EF migrations
│   ├── reports.sql                       view, TVF, stored procedure, example analytical queries
│   └── README.md
├── docs/screenshots/
├── docker-compose.yml
├── .editorconfig
└── LICENSE
```

## Design decisions

### Vertical slices instead of layers

Instead of `Controllers/Services/Repositories`, code is grouped by feature. A change to "booking" touches `Features/Appointments/BookAppointment.cs` and maybe its endpoint line, not four projects. Handlers are plain classes injected into Minimal API endpoints – MediatR would add indirection without adding value at this size. EF Core's `DbContext` is used directly in handlers (it already is a unit of work + repository).

### Slot calculation

`SlotCalculator` (`Features/Scheduling/SlotCalculator.cs`) is a **pure static function** with no EF, HTTP or clock dependencies:

```
slots(date) = windows for date.DayOfWeek, split into back-to-back slots of SlotMinutes
              (a trailing remainder shorter than one slot is dropped)
            − everything, if date falls inside a time-off range
            − slots overlapping any non-cancelled appointment  (start < bookedEnd && bookedStart < end)
            − slots starting at or before "now"
            → de-duplicated by start time, ordered
```

Overlap (not equality) is used when subtracting bookings, so an appointment created under an older slot length (e.g. 09:15–09:45 after switching from 15 to 30 minute slots) still blocks both affected slots. `SlotAvailabilityService` loads the inputs for one doctor/date with three small queries and calls the calculator. Because it is pure, it is covered by focused unit tests (window splitting, remainders, blocked ranges with inclusive edges, partial overlaps, adjacent bookings, "now" boundaries, overlapping windows, invalid slot lengths).

### Double-booking prevention

1. **Application check** – `BookAppointment` recomputes the free slots and only accepts a `StartTime` that is exactly one of them. If it is not, it distinguishes "already taken" (**409 Conflict**) from "not a slot at all" (**422**). It also rejects a patient holding two overlapping appointments.
2. **Database guarantee** – two concurrent requests can both pass step 1. The filtered unique index `(DoctorId, StartTime) WHERE Status <> 'Cancelled'` lets only one insert win; the handler catches the SQL Server unique-violation (error 2601/2627 on that index) and translates it into the same **409**. Cancelled rows are excluded from the index, so a cancelled slot can be booked again.

This was verified by firing 25 concurrent booking requests for the same slot against LocalDB: exactly one succeeded, the others received 409 – some from the application check and some from the index.

The index guards identical start times; partially overlapping bookings (only possible if a doctor changes slot lengths) are prevented by the application check.

### Date and time handling

ClinicHub models a single clinic, so appointment times are **clinic-local wall-clock times**:

- Stored as `datetime2` with `DateTimeKind.Unspecified` (`Appointments.StartTime/EndTime`); availability uses `time`, time off uses `date`. A 09:00 appointment is 09:00 regardless of DST changes – which is what patients and doctors mean.
- The API sends and expects ISO strings **without an offset** (`2026-12-08T09:30:00`). The booking validator rejects values with `Z` or an offset to avoid silent conversions.
- "Now" comes from `IClinicClock`, which converts `TimeProvider.GetUtcNow()` into the configured `Clinic:TimeZoneId` (default `Europe/London`). All rules (past slots, 2-hour cancellation cut-off, outcome recording) use this single clock, and tests replace it with a fake.
- Audit columns (`CreatedAtUtc`, `CancelledAtUtc`) and token expiry are UTC.
- The Angular app never converts these strings between time zones: dates are formatted as local `yyyy-MM-dd`, and times are displayed from the string as-is.

A multi-region product would instead store UTC (or `datetimeoffset`) plus the clinic's time zone per location; that trade-off is intentionally out of scope here.

### EF Core for writes, Dapper for reads

Transactional use cases go through EF Core (change tracking, migrations, constraints). The admin dashboard is a set of aggregations – easier to read and tune as SQL – so `GetDashboardStats` uses Dapper with one `QueryMultiple` round trip returning the summary, per-day counts and busiest doctors.

### Errors and validation

Expected failures are thrown as small typed exceptions (`NotFoundException`, `ConflictException`, `BusinessRuleException`, …) and converted by `GlobalExceptionHandler` (`IExceptionHandler`) into `ProblemDetails`; unexpected exceptions become a generic 500 and are logged. Request validation runs in a generic `ValidationFilter<T>` endpoint filter before the handler. The Angular `errorMessage()` helper turns any of these into a readable message.

### Frontend

- Standalone components, `OnPush` everywhere, state in signals; server data via `rxResource`, so changing a selection (e.g. the date in the booking flow) automatically re-fetches and cancels the stale request.
- Each role area (`/patient`, `/doctor`, `/admin`) is a lazily loaded route tree protected by a `canMatch` role guard; the shell shows navigation for the signed-in role only.
- A functional HTTP interceptor adds the bearer token and signs the user out on 401.
- Reactive forms with validation that mirrors the server (password policy, time window checks, overlapping windows are still re-validated by the API).
- The dashboard chart is plain HTML/CSS (no chart library): stacked bars with a legend, hover tooltip and a table view toggle.

## Testing

`backend/tests/ClinicHub.Tests` – 34 xUnit tests (44 cases including theory rows):

| Area | What is covered |
|------|-----------------|
| `SlotCalculatorTests` | slot splitting, trailing remainder, non-working days, blocked ranges (inclusive edges), booked and partially overlapping intervals, adjacent bookings, past/now boundary, merging windows, invalid slot length |
| `AppointmentRulesTests` | 2-hour patient cut-off (boundary cases), non-scheduled cancellation, admin override, outcome rules |
| `BookAppointmentTests` | happy path, double booking → conflict, cancelled slot reusable, off-grid / outside-hours times, past, blocked date, patient overlap, unknown doctor |
| `CancelAppointmentTests` | own appointment, inside cut-off, someone else's appointment, admin override |
| `SetMyAvailabilityValidatorTests` | overlapping windows, end before start, window shorter than a slot |

Handler tests use the EF Core InMemory provider; the filtered unique index itself is a SQL Server feature and was verified against LocalDB (see *Double-booking prevention*).

## Configuration and secrets

| Setting | Default | Notes |
|---------|---------|-------|
| `ConnectionStrings:ClinicHub` | LocalDB | |
| `Jwt:SigningKey` | *(empty)* | **Required.** `appsettings.Development.json` contains an obvious dev-only placeholder. The API refuses to start without a key of at least 32 characters. |
| `Jwt:Issuer` / `Jwt:Audience` / `Jwt:ExpiryMinutes` | `ClinicHub` / `ClinicHub.Client` / `120` | |
| `Clinic:TimeZoneId` | `Europe/London` | IANA or Windows id |
| `Clinic:CancellationCutoffHours` | `2` | |
| `Cors:AllowedOrigins` | `http://localhost:4203` | |
| `Database:MigrateOnStartup` / `Database:SeedDemoData` | `false` (`true` in Development) | |

For anything beyond local development, provide secrets through **user-secrets** or **environment variables** rather than appsettings files:

```bash
cd backend/src/ClinicHub.Api
dotnet user-secrets set "Jwt:SigningKey" "<a long random value>"
# or
export Jwt__SigningKey="<a long random value>"
export ConnectionStrings__ClinicHub="Server=...;Database=ClinicHubDb;..."
```

## Possible next steps

- Refresh tokens and account lockout; email confirmation for registrations.
- Notifications (email/SMS reminders) via a background job.
- Rescheduling and waiting lists; per-location time zones.
- Integration tests with Testcontainers for SQL Server; Angular component tests; CI pipeline.

## License

[MIT](LICENSE) © Hussein Afaneh
