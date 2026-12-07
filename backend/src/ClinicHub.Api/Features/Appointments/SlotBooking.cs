using ClinicHub.Api.Common.Errors;
using ClinicHub.Api.Common.Observability;
using ClinicHub.Api.Common.Persistence;
using ClinicHub.Api.Common.Scheduling;
using ClinicHub.Api.Common.Time;
using ClinicHub.Api.Data;
using ClinicHub.Api.Data.Configurations;
using ClinicHub.Api.Domain;
using ClinicHub.Api.Domain.Scheduling;
using Microsoft.EntityFrameworkCore;

namespace ClinicHub.Api.Features.Appointments;

/// <summary>
/// Booking rules shared by "book" and "reschedule": the start must be one of the doctor's currently free
/// slots, within the booking horizon, and must not overlap another appointment of the same patient.
/// Also owns the save step that maps the double-booking unique index violation to 409.
/// </summary>
public sealed class SlotBooking(
    ClinicHubDbContext db,
    SlotAvailabilityService slotService,
    IClinicClock clock,
    ClinicMetrics metrics)
{
    /// <param name="ignoreAppointmentId">The patient's appointment being replaced (reschedule), if any.</param>
    public async Task<TimeSlot> EnsureBookableAsync(int doctorId, DateTime start, int patientId, int? ignoreAppointmentId, CancellationToken ct)
    {
        if (!await db.Doctors.AnyAsync(d => d.Id == doctorId && d.IsActive, ct))
        {
            throw new NotFoundException("Doctor", doctorId);
        }

        if (start <= clock.Now)
        {
            throw new BusinessRuleException("Appointments cannot be booked in the past.");
        }

        var date = DateOnly.FromDateTime(start);
        if (date > clock.Today.AddDays(BookingPolicy.HorizonDays))
        {
            throw new BusinessRuleException($"Appointments can be booked at most {BookingPolicy.HorizonDays} days ahead.");
        }

        // Application-level check: the requested start must be one of the currently free slots.
        var slots = await slotService.GetAvailableSlotsAsync(doctorId, date, ct);
        var slot = slots.FirstOrDefault(s => s.Start == start);
        if (slot is null)
        {
            var taken = await db.Appointments.AnyAsync(a =>
                a.DoctorId == doctorId &&
                a.Status != AppointmentStatus.Cancelled &&
                a.StartTime <= start && a.EndTime > start, ct);

            if (taken)
            {
                metrics.BookingConflict("application_check");
                throw new ConflictException("This slot has already been booked. Please choose another time.");
            }

            throw new BusinessRuleException("The requested time is not an available slot for this doctor.");
        }

        var patientBusy = await db.Appointments.AnyAsync(a =>
            a.PatientId == patientId &&
            a.Id != ignoreAppointmentId &&
            a.Status != AppointmentStatus.Cancelled &&
            a.StartTime < slot.End && a.EndTime > slot.Start, ct);
        if (patientBusy)
        {
            throw new ConflictException("You already have another appointment at this time.");
        }

        return slot;
    }

    /// <summary>
    /// Inserts the staged appointment and then runs <paramref name="afterInsert"/> (audit, outbox, ...) that
    /// needs its generated id, all in one transaction. A concurrent request that won the race surfaces as a
    /// unique index violation and becomes the same 409 as the application-level check.
    /// </summary>
    public async Task SaveAsync(Appointment appointment, Action afterInsert, CancellationToken ct)
    {
        try
        {
            await db.InTransactionAsync(async token =>
            {
                await db.SaveChangesAsync(token);
                afterInsert();
                await db.SaveChangesAsync(token);
                return appointment.Id;
            }, ct);
        }
        catch (DbUpdateException ex) when (ex.IsUniqueConstraintViolation(AppointmentConfiguration.DoubleBookingIndexName))
        {
            metrics.BookingConflict("unique_index");
            throw new ConflictException("This slot has just been booked by someone else. Please choose another time.");
        }
    }
}
