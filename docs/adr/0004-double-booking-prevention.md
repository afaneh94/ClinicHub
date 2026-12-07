# ADR 0004 – Double-booking prevention

**Status:** Accepted

## Context

Two patients can request the same slot at the same moment. An application-level "is it free?" check alone is a
classic check-then-act race; serializable transactions or application locks would serialize all bookings for
all doctors.

## Decision

Two layers:

1. **Application check** – `SlotBooking.EnsureBookableAsync` recomputes the doctor's free slots with the pure
   `SlotCalculator` and only accepts a `StartTime` that is exactly one of them. It distinguishes "taken"
   (**409 Conflict**) from "not a slot" (**422**), and rejects a patient holding an overlapping appointment.
2. **Database guarantee** – the filtered unique index
   `UX_Appointments_Doctor_StartTime_Active (DoctorId, StartTime) WHERE Status <> 'Cancelled'` lets exactly one
   concurrent insert win. `SlotBooking.SaveAsync` maps SQL errors 2601/2627 on that index to the same 409.
   Cancelled rows are excluded, so a freed slot can be re-booked.

Rescheduling uses the same path with the current appointment ignored, inserting the new appointment and cancelling
the old one in one transaction (`RescheduledFromAppointmentId` links them).

Booking conflicts are counted by `clinichub.booking.conflicts` with a `detected_by` tag (`application_check` / `unique_index`),
so it is visible how often the race actually happens.

## Consequences

- Correct under concurrency without locks; the cost is one index.
- Verified by `BookingTests.Concurrent_requests_for_the_same_slot_produce_exactly_one_booking`, which fires 12
  parallel requests at real SQL Server and asserts exactly one 201 and eleven 409s.
- The index protects identical start times only. Partially overlapping bookings could only arise if a doctor
  changed slot length; those are prevented by the application check, not the database.

## Alternatives considered

- **Serializable transaction / `UPDLOCK` on a range** – correct, but blocks unrelated bookings and is easy to get
  subtly wrong.
- **`sp_getapplock` per doctor and day** – workable, but adds a lock protocol every write path must remember.
- **Pre-materialized slot rows with optimistic concurrency** – natural for fixed schedules, but availability here
  is derived from windows and time off, so slots would need regenerating whenever a doctor edits their week.
