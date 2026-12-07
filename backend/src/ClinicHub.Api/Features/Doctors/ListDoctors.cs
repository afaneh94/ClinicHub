using ClinicHub.Api.Common.Errors;
using ClinicHub.Api.Common.Handlers;
using ClinicHub.Api.Data;
using ClinicHub.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace ClinicHub.Api.Features.Doctors;

public static class ListDoctors
{
    public sealed class Handler(ClinicHubDbContext db) : IHandler
    {
        public async Task<IReadOnlyList<DoctorDto>> HandleAsync(int? specialtyId, bool includeInactive, CancellationToken ct)
        {
            var query = db.Doctors.AsNoTracking();
            if (specialtyId is not null)
            {
                query = query.Where(d => d.SpecialtyId == specialtyId);
            }
            if (!includeInactive)
            {
                query = query.Where(d => d.IsActive);
            }

            return await query
                .OrderBy(d => d.User.FullName)
                .Select(ToDto)
                .ToListAsync(ct);
        }
    }

    internal static readonly System.Linq.Expressions.Expression<Func<Doctor, DoctorDto>> ToDto = d =>
        new DoctorDto(d.Id, d.UserId, d.User.FullName, d.User.Email, d.SpecialtyId, d.Specialty.Name, d.Bio, d.IsActive);
}

public static class GetDoctor
{
    public sealed class Handler(ClinicHubDbContext db) : IHandler
    {
        public async Task<DoctorDto> HandleAsync(int id, CancellationToken ct) =>
            await db.Doctors.AsNoTracking().Where(d => d.Id == id).Select(ListDoctors.ToDto).FirstOrDefaultAsync(ct)
            ?? throw new NotFoundException("Doctor", id);
    }
}
