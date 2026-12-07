using ClinicHub.Api.Common.Auditing;
using ClinicHub.Api.Common.Errors;
using ClinicHub.Api.Common.Handlers;
using ClinicHub.Api.Common.Messaging;
using ClinicHub.Api.Common.Observability;
using ClinicHub.Api.Common.Time;
using ClinicHub.Api.Data;
using ClinicHub.Api.Domain;
using ClinicHub.Api.Domain.Events;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace ClinicHub.Api.Features.Appointments;

/// <summary>
/// Patient moves an appointment to another free slot with the same doctor. Atomic: the new appointment
/// is booked and the old one cancelled in one transaction, so the patient never ends up with both or
/// neither. The old appointment must still be cancellable and the new slot must pass the booking rules.
/// </summary>
public static class RescheduleAppointment
{
    /// <param name="StartTime">New clinic-local start time without offset.</param>
    public sealed record Request(DateTime StartTime);

    public sealed class Validator : AbstractValidator<Request>
    {
        public Validator() => RuleFor(r => r.StartTime).MustBeClinicLocal();
    }

    public sealed class Handler(
        ClinicHubDbContext db,
        SlotBooking booking,
        IClinicClock clock,
        IOptions<ClinicOptions> options,
        IAuditTrail audit,
        IOutbox outbox,
        WaitlistPromotion waitlist,
        ClinicMetrics metrics) : IHandler
    {
        public async Task<AppointmentDto> HandleAsync(int appointmentId, int patientId, Request request, CancellationToken ct)
        {
            var current = await db.Appointments.FirstOrDefaultAsync(a => a.Id == appointmentId && a.PatientId == patientId, ct)
                ?? throw new NotFoundException("Appointment", appointmentId);

            // Moving an appointment releases its slot, so it is subject to the same cut-off as cancelling.
            AppointmentRules.EnsureCanCancel(current, clock.Now, options.Value.CancellationCutoffHours, isAdmin: false);

            if (request.StartTime == current.StartTime)
            {
                throw new BusinessRuleException("The appointment is already at this time.");
            }

            var slot = await booking.EnsureBookableAsync(current.DoctorId, request.StartTime, patientId, ignoreAppointmentId: current.Id, ct);

            current.Status = AppointmentStatus.Cancelled;
            current.CancelledAtUtc = clock.UtcNow;

            var replacement = new Appointment
            {
                DoctorId = current.DoctorId,
                PatientId = patientId,
                StartTime = slot.Start,
                EndTime = slot.End,
                Reason = current.Reason,
                Status = AppointmentStatus.Scheduled,
                CreatedAtUtc = clock.UtcNow,
                RescheduledFromAppointmentId = current.Id
            };
            db.Appointments.Add(replacement);
            await waitlist.NotifyNextInLineAsync(current, ct);

            await booking.SaveAsync(replacement, () =>
            {
                audit.Record(AuditActions.AppointmentRescheduled, nameof(Appointment), replacement.Id,
                    $"Moved from appointment {current.Id} ({current.StartTime:yyyy-MM-dd HH:mm}) to {replacement.StartTime:yyyy-MM-dd HH:mm}");
                outbox.Enqueue(new AppointmentRescheduled(current.Id, replacement.Id));
            }, ct);

            metrics.AppointmentRescheduled();

            return await db.Appointments
                .AsNoTracking()
                .Where(a => a.Id == replacement.Id)
                .Select(AppointmentDto.Projection)
                .FirstAsync(ct);
        }
    }
}
