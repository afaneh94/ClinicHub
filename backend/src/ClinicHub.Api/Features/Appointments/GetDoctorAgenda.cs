using ClinicHub.Api.Common.Auditing;
using ClinicHub.Api.Common.Handlers;
using ClinicHub.Api.Data;
using ClinicHub.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace ClinicHub.Api.Features.Appointments;

public static class GetDoctorAgenda
{
    public sealed record Response(DateOnly Date, IReadOnlyList<AppointmentDto> Appointments);

    public sealed class Handler(ClinicHubDbContext db, IAuditTrail audit) : IHandler
    {
        public async Task<Response> HandleAsync(int doctorId, DateOnly date, CancellationToken ct)
        {
            var dayStart = date.ToDateTime(TimeOnly.MinValue);
            var dayEnd = dayStart.AddDays(1);

            var items = await db.Appointments
                .AsNoTracking()
                .Where(a => a.DoctorId == doctorId && a.StartTime >= dayStart && a.StartTime < dayEnd)
                .OrderBy(a => a.StartTime)
                .Select(AppointmentDto.Projection)
                .ToListAsync(ct);

            // Visit notes are clinical data: record every disclosure, as a medical records system would.
            var withNotes = items.Where(a => a.VisitNotes is not null).ToList();
            foreach (var appointment in withNotes)
            {
                audit.Record(AuditActions.VisitNotesViewed, nameof(Appointment), appointment.Id, "Doctor agenda");
            }
            if (withNotes.Count > 0)
            {
                await db.SaveChangesAsync(ct);
            }

            return new Response(date, items);
        }
    }
}
