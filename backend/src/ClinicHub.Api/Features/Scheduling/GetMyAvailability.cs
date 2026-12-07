using ClinicHub.Api.Common.Handlers;
using ClinicHub.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace ClinicHub.Api.Features.Scheduling;

public static class GetMyAvailability
{
    public sealed class Handler(ClinicHubDbContext db) : IHandler
    {
        public async Task<IReadOnlyList<AvailabilityWindowDto>> HandleAsync(int doctorId, CancellationToken ct) =>
            await db.DoctorAvailability
                .AsNoTracking()
                .Where(a => a.DoctorId == doctorId)
                .OrderBy(a => a.DayOfWeek).ThenBy(a => a.StartTime)
                .Select(a => new AvailabilityWindowDto(a.DayOfWeek, a.StartTime, a.EndTime, a.SlotMinutes))
                .ToListAsync(ct);
    }
}
