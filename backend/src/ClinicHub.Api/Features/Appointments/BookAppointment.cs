using ClinicHub.Api.Common.Auditing;
using ClinicHub.Api.Common.Errors;
using ClinicHub.Api.Common.Persistence;
using ClinicHub.Api.Common.Handlers;
using ClinicHub.Api.Common.Messaging;
using ClinicHub.Api.Common.Observability;
using ClinicHub.Api.Common.Scheduling;
using ClinicHub.Api.Common.Time;
using ClinicHub.Api.Data;
using ClinicHub.Api.Data.Configurations;
using ClinicHub.Api.Domain;
using ClinicHub.Api.Domain.Events;
using ClinicHub.Api.Domain.Scheduling;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace ClinicHub.Api.Features.Appointments;

public static class BookAppointment
{
    /// <param name="StartTime">Clinic-local start time without offset, e.g. "2026-12-08T09:30:00".</param>
    public sealed record Request(int DoctorId, DateTime StartTime, string? Reason);

    public sealed class Validator : AbstractValidator<Request>
    {
        public Validator()
        {
            RuleFor(r => r.DoctorId).GreaterThan(0);
            RuleFor(r => r.StartTime)
                .NotEmpty()
                .Must(t => t.Kind == DateTimeKind.Unspecified)
                .WithMessage("StartTime must be a clinic-local time without a UTC offset (e.g. 2026-12-08T09:30:00).");
            RuleFor(r => r.Reason).MaximumLength(500);
        }
    }

    public sealed class Handler(
        ClinicHubDbContext db,
        SlotAvailabilityService slotService,
        IClinicClock clock,
        IAuditTrail audit,
        IOutbox outbox,
        ClinicMetrics metrics) : IHandler
    {
        public async Task<AppointmentDto> HandleAsync(int patientId, Request request, CancellationToken ct)
        {
            var now = clock.Now;
            var start = request.StartTime;

            if (!await db.Doctors.AnyAsync(d => d.Id == request.DoctorId && d.IsActive, ct))
            {
                throw new NotFoundException("Doctor", request.DoctorId);
            }

            if (start <= now)
            {
                throw new BusinessRuleException("Appointments cannot be booked in the past.");
            }

            var date = DateOnly.FromDateTime(start);
            if (date > clock.Today.AddDays(BookingPolicy.HorizonDays))
            {
                throw new BusinessRuleException($"Appointments can be booked at most {BookingPolicy.HorizonDays} days ahead.");
            }

            // Application-level check: the requested start must be one of the currently free slots.
            var slots = await slotService.GetAvailableSlotsAsync(request.DoctorId, date, ct);
            var slot = slots.FirstOrDefault(s => s.Start == start);
            if (slot is null)
            {
                var taken = await db.Appointments.AnyAsync(a =>
                    a.DoctorId == request.DoctorId &&
                    a.Status != AppointmentStatus.Cancelled &&
                    a.StartTime <= start && a.EndTime > start, ct);

                if (taken)
                {
                    metrics.BookingConflict("application_check");
                }

                throw taken
                    ? new ConflictException("This slot has already been booked. Please choose another time.")
                    : new BusinessRuleException("The requested time is not an available slot for this doctor.");
            }

            var patientBusy = await db.Appointments.AnyAsync(a =>
                a.PatientId == patientId &&
                a.Status != AppointmentStatus.Cancelled &&
                a.StartTime < slot.End && a.EndTime > slot.Start, ct);
            if (patientBusy)
            {
                throw new ConflictException("You already have another appointment at this time.");
            }

            var appointment = new Appointment
            {
                DoctorId = request.DoctorId,
                PatientId = patientId,
                StartTime = slot.Start,
                EndTime = slot.End,
                Reason = request.Reason?.Trim(),
                Status = AppointmentStatus.Scheduled,
                CreatedAtUtc = clock.UtcNow
            };
            db.Appointments.Add(appointment);

            try
            {
                await db.InTransactionAsync(async token =>
                {
                    await db.SaveChangesAsync(token); // generates the appointment id referenced below
                    audit.Record(AuditActions.AppointmentBooked, nameof(Appointment), appointment.Id,
                        $"Doctor {appointment.DoctorId}, {appointment.StartTime:yyyy-MM-dd HH:mm}");
                    outbox.Enqueue(new AppointmentBooked(appointment.Id));
                    await db.SaveChangesAsync(token);
                    return appointment.Id;
                }, ct);
            }
            catch (DbUpdateException ex) when (ex.IsUniqueConstraintViolation(AppointmentConfiguration.DoubleBookingIndexName))
            {
                // A concurrent request won the race between our check and the insert.
                metrics.BookingConflict("unique_index");
                throw new ConflictException("This slot has just been booked by someone else. Please choose another time.");
            }

            metrics.AppointmentBooked();

            return await db.Appointments
                .AsNoTracking()
                .Where(a => a.Id == appointment.Id)
                .Select(AppointmentDto.Projection)
                .FirstAsync(ct);
        }
    }
}
