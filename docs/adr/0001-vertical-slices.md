# ADR 0001 – Vertical slices with plain handlers

**Status:** Accepted

## Context

ClinicHub is a single deployable API with roughly forty use cases across auth, scheduling, appointments,
waitlist, notifications, auditing and reporting. Most changes are "change how booking works" rather than
"change how we talk to the database". A classic Controllers/Services/Repositories layering spreads one use case
across four folders and invites thin pass-through services.

## Decision

- Code is grouped by feature under `Features/<Area>/`. Each use case is one file: a static class containing its
  request/response records, its FluentValidation validator and a `sealed class Handler : IHandler`.
- Endpoints (`<Area>Endpoints.cs`) are Minimal API route groups that inject the handler directly. Handlers are
  discovered by reflection and registered as scoped services. No mediator library.
- Handlers use `ClinicHubDbContext` directly; EF Core already provides unit of work and repositories.
- Cross-cutting infrastructure lives in `Common/` (auth, errors, observability, messaging, security), entities and
  pure domain logic in `Domain/` (e.g. `Domain/Scheduling/SlotCalculator`), persistence in `Data/`.
- The rules are enforced by `tests/ClinicHub.ArchitectureTests` (NetArchTest): a slice may not depend on another
  slice; `Domain` depends on nothing in the app nor on EF/ASP.NET/Dapper; `Common` and `Data` may not depend on
  `Features`; handlers are sealed, named `Handler` and live in `Features`; Dapper is only used by the dashboard.

Logic that several slices need is moved *down*, not shared sideways: `SlotAvailabilityService` lives in
`Common/Scheduling`, `BookingPolicy` and `SlotCalculator` in `Domain/Scheduling`. Slices talk to each other
asynchronously through domain events in the outbox (ADR 0005), e.g. Appointments publishes
`AppointmentCancelled` and Notifications handles it.

## Consequences

- A use case can be read top to bottom in one file; adding one does not touch shared files except the endpoint map.
- Some duplication between slices (small DTOs, similar queries) is accepted in exchange for independence.
- Without the architecture tests, cross-slice references would creep back in; the tests made two existing
  violations visible (slot logic and password rules were referenced across slices) and those were moved.

## Alternatives considered

- **Layered architecture / Clean Architecture projects** – more ceremony than this size needs; project boundaries
  are coarser than slice boundaries anyway.
- **MediatR** – pipeline behaviours are handy, but endpoint filters already cover validation, and direct injection
  keeps "go to definition" working. Licensing changes in 2025 were a further (minor) reason.
