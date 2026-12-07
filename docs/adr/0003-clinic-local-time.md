# ADR 0003 – Store appointment times as clinic-local wall-clock time

**Status:** Accepted

## Context

ClinicHub models a single clinic. Doctors define availability as "Mondays 09:00–12:00", and a 09:00 appointment
must stay 09:00 across daylight-saving changes. Storing UTC would make "Mondays 09:00" shift by an hour twice a year
unless every calculation converted through the clinic's time zone.

## Decision

- Appointment `StartTime`/`EndTime` are `datetime2` holding clinic-local wall-clock time
  (`DateTimeKind.Unspecified`); availability uses `time`, time off uses `date`.
- The API exchanges these as ISO strings **without** an offset (`2026-12-08T09:30:00`). Validators reject
  values with `Z` or an offset (`ClinicLocalTimeRules.MustBeClinicLocal`) to avoid silent conversions.
- "Now" comes from `IClinicClock`, which converts the injected `TimeProvider`'s UTC time to `Clinic:TimeZoneId`
  (validated at startup). All rules – past slots, the 2-hour cancellation cut-off, outcome recording, reminders –
  use this one clock. Tests replace `TimeProvider` with a settable fake.
- Technical timestamps (`CreatedAtUtc`, `OccurredAtUtc`, token expiry, outbox scheduling) are UTC and named `*Utc`.
- The Angular app never converts appointment times; it formats dates as local `yyyy-MM-dd` and displays times
  from the string. `*Utc` values are parsed explicitly as UTC (`parseUtc`).

## Consequences

- Scheduling logic is simple and DST-proof for one location.
- During the DST "fall back" hour, one wall-clock time occurs twice; with 30-minute slots this has not been
  addressed and would need an explicit rule if the clinic opened at night.
- Multiple clinics in different time zones would require a migration (see below).

## Alternatives considered

- **UTC everywhere** – the standard default, but every availability calculation would need time-zone conversion
  and DST-aware tests, for no benefit with a single location.
- **`datetimeoffset`** – records the offset at booking time, but the offset is not what users reason about; the
  clinic's time zone is. For a multi-site product the right model is local time *plus* a per-location time zone id.
