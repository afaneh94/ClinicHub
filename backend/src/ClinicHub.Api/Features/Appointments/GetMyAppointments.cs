using ClinicHub.Api.Common.Handlers;
using ClinicHub.Api.Common.Time;
using ClinicHub.Api.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace ClinicHub.Api.Features.Appointments;

public enum AppointmentScope
{
    Upcoming,
    Past
}

public static class GetMyAppointments
{
    public sealed class Handler(ClinicHubDbContext db, IClinicClock clock, IOptions<ClinicOptions> options) : IHandler
    {
        public async Task<IReadOnlyList<AppointmentDto>> HandleAsync(int patientId, AppointmentScope scope, CancellationToken ct)
        {
            var now = clock.Now;
            var query = db.Appointments.AsNoTracking().Where(a => a.PatientId == patientId);

            query = scope == AppointmentScope.Upcoming
                ? query.Where(a => a.StartTime >= now).OrderBy(a => a.StartTime)
                : query.Where(a => a.StartTime < now).OrderByDescending(a => a.StartTime);

            var items = await query.Select(AppointmentDto.Projection).ToListAsync(ct);
            var cutoff = TimeSpan.FromHours(options.Value.CancellationCutoffHours);

            return items
                .Select(a => a with { CanCancel = a.Status == Domain.AppointmentStatus.Scheduled && a.StartTime - now > cutoff })
                .ToList();
        }
    }
}
