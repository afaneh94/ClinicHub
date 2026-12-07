using ClinicHub.Api.Common.Auditing;
using ClinicHub.Api.Common.Errors;
using ClinicHub.Api.Common.Handlers;
using ClinicHub.Api.Common.Messaging;
using ClinicHub.Api.Common.Observability;
using ClinicHub.Api.Common.Time;
using ClinicHub.Api.Data;
using ClinicHub.Api.Domain;
using ClinicHub.Api.Domain.Events;
using Microsoft.Extensions.Options;

namespace ClinicHub.Api.Features.Appointments;

public static class CancelAppointment
{
    public sealed class Handler(ClinicHubDbContext db, IClinicClock clock, IOptions<ClinicOptions> options, IAuditTrail audit, IOutbox outbox, WaitlistPromotion waitlist, ClinicMetrics metrics) : IHandler
    {
        public async Task HandleAsync(int appointmentId, int userId, bool isAdmin, CancellationToken ct)
        {
            var appointment = await db.Appointments.FindAsync([appointmentId], ct)
                ?? throw new NotFoundException("Appointment", appointmentId);

            if (!isAdmin && appointment.PatientId != userId)
            {
                // Don't reveal that someone else's appointment exists.
                throw new NotFoundException("Appointment", appointmentId);
            }

            AppointmentRules.EnsureCanCancel(appointment, clock.Now, options.Value.CancellationCutoffHours, isAdmin);

            appointment.Status = AppointmentStatus.Cancelled;
            appointment.CancelledAtUtc = clock.UtcNow;
            audit.Record(AuditActions.AppointmentCancelled, nameof(Appointment), appointment.Id,
                isAdmin ? "Cancelled by admin" : "Cancelled by patient");
            outbox.Enqueue(new AppointmentCancelled(appointment.Id, isAdmin));
            await waitlist.NotifyNextInLineAsync(appointment, ct);
            await db.SaveChangesAsync(ct);
            metrics.AppointmentCancelled(isAdmin ? "admin" : "patient");
        }
    }
}
