using ClinicHub.Api.Common.Auditing;
using ClinicHub.Api.Common.Errors;
using ClinicHub.Api.Common.Handlers;
using ClinicHub.Api.Common.Time;
using ClinicHub.Api.Data;
using ClinicHub.Api.Domain;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace ClinicHub.Api.Features.Appointments;

/// <summary>Doctor marks an appointment Completed or NoShow and optionally records visit notes.</summary>
public static class RecordOutcome
{
    public sealed record Request(AppointmentStatus Status, string? VisitNotes);

    public sealed class Validator : AbstractValidator<Request>
    {
        public Validator()
        {
            RuleFor(r => r.Status)
                .Must(s => s is AppointmentStatus.Completed or AppointmentStatus.NoShow)
                .WithMessage("Status must be Completed or NoShow.");
            RuleFor(r => r.VisitNotes).MaximumLength(4000);
        }
    }

    public sealed class Handler(ClinicHubDbContext db, IClinicClock clock, IAuditTrail audit) : IHandler
    {
        public async Task<AppointmentDto> HandleAsync(int appointmentId, int doctorId, Request request, CancellationToken ct)
        {
            var appointment = await db.Appointments.FirstOrDefaultAsync(a => a.Id == appointmentId && a.DoctorId == doctorId, ct)
                ?? throw new NotFoundException("Appointment", appointmentId);

            AppointmentRules.EnsureCanRecordOutcome(appointment, request.Status, clock.Now);

            appointment.Status = request.Status;
            appointment.VisitNotes = string.IsNullOrWhiteSpace(request.VisitNotes) ? appointment.VisitNotes : request.VisitNotes.Trim();
            audit.Record(AuditActions.AppointmentOutcomeRecorded, nameof(Appointment), appointment.Id,
                $"Outcome {request.Status}" + (string.IsNullOrWhiteSpace(request.VisitNotes) ? string.Empty : ", visit notes updated"));
            await db.SaveChangesAsync(ct);

            return await db.Appointments.AsNoTracking()
                .Where(a => a.Id == appointmentId)
                .Select(AppointmentDto.Projection)
                .FirstAsync(ct);
        }
    }
}
