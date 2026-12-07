using ClinicHub.Api.Common.Auditing;
using ClinicHub.Api.Common.Handlers;
using ClinicHub.Api.Common.Messaging;
using ClinicHub.Api.Common.Observability;
using ClinicHub.Api.Common.Time;
using ClinicHub.Api.Data;
using ClinicHub.Api.Domain;
using ClinicHub.Api.Domain.Events;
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
            RuleFor(r => r.StartTime).MustBeClinicLocal();
            RuleFor(r => r.Reason).MaximumLength(500);
        }
    }

    public sealed class Handler(
        ClinicHubDbContext db,
        SlotBooking booking,
        IClinicClock clock,
        IAuditTrail audit,
        IOutbox outbox,
        ClinicMetrics metrics) : IHandler
    {
        public async Task<AppointmentDto> HandleAsync(int patientId, Request request, CancellationToken ct)
        {
            var slot = await booking.EnsureBookableAsync(request.DoctorId, request.StartTime, patientId, ignoreAppointmentId: null, ct);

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

            await booking.SaveAsync(appointment, () =>
            {
                audit.Record(AuditActions.AppointmentBooked, nameof(Appointment), appointment.Id,
                    $"Doctor {appointment.DoctorId}, {appointment.StartTime:yyyy-MM-dd HH:mm}");
                outbox.Enqueue(new AppointmentBooked(appointment.Id));
            }, ct);

            metrics.AppointmentBooked();

            return await db.Appointments
                .AsNoTracking()
                .Where(a => a.Id == appointment.Id)
                .Select(AppointmentDto.Projection)
                .FirstAsync(ct);
        }
    }
}

internal static class ClinicLocalTimeRules
{
    public static IRuleBuilderOptions<T, DateTime> MustBeClinicLocal<T>(this IRuleBuilder<T, DateTime> rule) =>
        rule.NotEmpty()
            .Must(t => t.Kind == DateTimeKind.Unspecified)
            .WithMessage("StartTime must be a clinic-local time without a UTC offset (e.g. 2026-12-08T09:30:00).");
}
