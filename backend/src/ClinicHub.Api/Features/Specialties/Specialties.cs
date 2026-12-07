using ClinicHub.Api.Common.Errors;
using ClinicHub.Api.Common.Handlers;
using ClinicHub.Api.Data;
using ClinicHub.Api.Domain;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace ClinicHub.Api.Features.Specialties;

public sealed record SpecialtyDto(int Id, string Name, string? Description, int DoctorCount);

public sealed record SpecialtyRequest(string Name, string? Description);

public sealed class SpecialtyRequestValidator : AbstractValidator<SpecialtyRequest>
{
    public SpecialtyRequestValidator()
    {
        RuleFor(r => r.Name).NotEmpty().MaximumLength(100);
        RuleFor(r => r.Description).MaximumLength(500);
    }
}

public static class ListSpecialties
{
    public sealed class Handler(ClinicHubDbContext db) : IHandler
    {
        public async Task<IReadOnlyList<SpecialtyDto>> HandleAsync(CancellationToken ct) =>
            await db.Specialties
                .AsNoTracking()
                .OrderBy(s => s.Name)
                .Select(s => new SpecialtyDto(s.Id, s.Name, s.Description, s.Doctors.Count(d => d.IsActive)))
                .ToListAsync(ct);
    }
}

public static class CreateSpecialty
{
    public sealed class Handler(ClinicHubDbContext db) : IHandler
    {
        public async Task<SpecialtyDto> HandleAsync(SpecialtyRequest request, CancellationToken ct)
        {
            var name = request.Name.Trim();
            if (await db.Specialties.AnyAsync(s => s.Name == name, ct))
            {
                throw new ConflictException($"Specialty '{name}' already exists.");
            }

            var specialty = new Specialty { Name = name, Description = request.Description?.Trim() };
            db.Specialties.Add(specialty);
            await db.SaveChangesAsync(ct);
            return new SpecialtyDto(specialty.Id, specialty.Name, specialty.Description, 0);
        }
    }
}

public static class UpdateSpecialty
{
    public sealed class Handler(ClinicHubDbContext db) : IHandler
    {
        public async Task<SpecialtyDto> HandleAsync(int id, SpecialtyRequest request, CancellationToken ct)
        {
            var specialty = await db.Specialties.FindAsync([id], ct) ?? throw new NotFoundException("Specialty", id);
            var name = request.Name.Trim();
            if (await db.Specialties.AnyAsync(s => s.Name == name && s.Id != id, ct))
            {
                throw new ConflictException($"Specialty '{name}' already exists.");
            }

            specialty.Name = name;
            specialty.Description = request.Description?.Trim();
            await db.SaveChangesAsync(ct);

            var doctorCount = await db.Doctors.CountAsync(d => d.SpecialtyId == id && d.IsActive, ct);
            return new SpecialtyDto(specialty.Id, specialty.Name, specialty.Description, doctorCount);
        }
    }
}

public static class DeleteSpecialty
{
    public sealed class Handler(ClinicHubDbContext db) : IHandler
    {
        public async Task HandleAsync(int id, CancellationToken ct)
        {
            var specialty = await db.Specialties.FindAsync([id], ct) ?? throw new NotFoundException("Specialty", id);
            if (await db.Doctors.AnyAsync(d => d.SpecialtyId == id, ct))
            {
                throw new ConflictException("Cannot delete a specialty that still has doctors assigned.");
            }

            db.Specialties.Remove(specialty);
            await db.SaveChangesAsync(ct);
        }
    }
}
