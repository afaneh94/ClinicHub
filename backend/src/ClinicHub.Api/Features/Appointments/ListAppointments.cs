using ClinicHub.Api.Common.Handlers;
using ClinicHub.Api.Common.Http;
using ClinicHub.Api.Data;
using ClinicHub.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace ClinicHub.Api.Features.Appointments;

/// <summary>Admin view of all appointments with simple filters and paging.</summary>
public static class ListAppointments
{
    public sealed record Query(DateOnly? From, DateOnly? To, int? DoctorId, AppointmentStatus? Status, int Page = 1, int PageSize = 20);

    public sealed class Handler(ClinicHubDbContext db) : IHandler
    {
        public async Task<PagedResult<AppointmentDto>> HandleAsync(Query query, CancellationToken ct)
        {
            var page = Math.Max(1, query.Page);
            var pageSize = Math.Clamp(query.PageSize, 1, 100);

            var appointments = db.Appointments.AsNoTracking();
            if (query.From is { } from)
            {
                var fromDate = from.ToDateTime(TimeOnly.MinValue);
                appointments = appointments.Where(a => a.StartTime >= fromDate);
            }
            if (query.To is { } to)
            {
                var toExclusive = to.AddDays(1).ToDateTime(TimeOnly.MinValue);
                appointments = appointments.Where(a => a.StartTime < toExclusive);
            }
            if (query.DoctorId is { } doctorId)
            {
                appointments = appointments.Where(a => a.DoctorId == doctorId);
            }
            if (query.Status is { } status)
            {
                appointments = appointments.Where(a => a.Status == status);
            }

            var total = await appointments.CountAsync(ct);
            var items = await appointments
                .OrderByDescending(a => a.StartTime)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(AppointmentDto.Projection)
                .ToListAsync(ct);

            // Data minimisation: the front desk manages bookings and has no need for clinical notes.
            return new PagedResult<AppointmentDto>(items.Select(a => a with { VisitNotes = null }).ToList(), page, pageSize, total);
        }
    }
}
