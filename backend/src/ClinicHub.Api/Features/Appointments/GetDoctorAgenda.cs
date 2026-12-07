using ClinicHub.Api.Common.Handlers;
using ClinicHub.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace ClinicHub.Api.Features.Appointments;

public static class GetDoctorAgenda
{
    public sealed record Response(DateOnly Date, IReadOnlyList<AppointmentDto> Appointments);

    public sealed class Handler(ClinicHubDbContext db) : IHandler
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

            return new Response(date, items);
        }
    }
}
