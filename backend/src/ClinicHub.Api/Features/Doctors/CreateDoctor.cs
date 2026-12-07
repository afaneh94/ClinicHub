using ClinicHub.Api.Common.Auth;
using ClinicHub.Api.Common.Errors;
using ClinicHub.Api.Common.Handlers;
using ClinicHub.Api.Common.Time;
using ClinicHub.Api.Common.Validation;
using ClinicHub.Api.Data;
using ClinicHub.Api.Domain;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace ClinicHub.Api.Features.Doctors;

/// <summary>Admin creates a doctor: a user account with the Doctor role plus its doctor profile.</summary>
public static class CreateDoctor
{
    public sealed record Request(string Email, string Password, string FullName, int SpecialtyId, string? Bio);

    public sealed class Validator : AbstractValidator<Request>
    {
        public Validator()
        {
            RuleFor(r => r.Email).NotEmpty().EmailAddress().MaximumLength(256);
            RuleFor(r => r.FullName).NotEmpty().MaximumLength(150);
            RuleFor(r => r.SpecialtyId).GreaterThan(0);
            RuleFor(r => r.Bio).MaximumLength(1000);
            RuleFor(r => r.Password).ApplyPasswordPolicy();
        }
    }

    public sealed class Handler(ClinicHubDbContext db, IPasswordService passwords, IClinicClock clock) : IHandler
    {
        public async Task<DoctorDto> HandleAsync(Request request, CancellationToken ct)
        {
            var email = request.Email.Trim().ToLowerInvariant();
            if (await db.Users.AnyAsync(u => u.Email == email, ct))
            {
                throw new ConflictException("An account with this email already exists.");
            }

            var specialty = await db.Specialties.FindAsync([request.SpecialtyId], ct)
                ?? throw new NotFoundException("Specialty", request.SpecialtyId);

            var user = new User
            {
                Email = email,
                FullName = request.FullName.Trim(),
                Role = UserRole.Doctor,
                CreatedAtUtc = clock.UtcNow
            };
            user.PasswordHash = passwords.Hash(user, request.Password);

            var doctor = new Doctor { User = user, Specialty = specialty, Bio = request.Bio?.Trim() };
            db.Doctors.Add(doctor);
            await db.SaveChangesAsync(ct);

            return new DoctorDto(doctor.Id, user.Id, user.FullName, user.Email, specialty.Id, specialty.Name, doctor.Bio, doctor.IsActive);
        }
    }
}

public static class UpdateDoctor
{
    public sealed record Request(string FullName, int SpecialtyId, string? Bio, bool IsActive);

    public sealed class Validator : AbstractValidator<Request>
    {
        public Validator()
        {
            RuleFor(r => r.FullName).NotEmpty().MaximumLength(150);
            RuleFor(r => r.SpecialtyId).GreaterThan(0);
            RuleFor(r => r.Bio).MaximumLength(1000);
        }
    }

    public sealed class Handler(ClinicHubDbContext db) : IHandler
    {
        public async Task<DoctorDto> HandleAsync(int id, Request request, CancellationToken ct)
        {
            var doctor = await db.Doctors.Include(d => d.User).FirstOrDefaultAsync(d => d.Id == id, ct)
                ?? throw new NotFoundException("Doctor", id);
            var specialty = await db.Specialties.FindAsync([request.SpecialtyId], ct)
                ?? throw new NotFoundException("Specialty", request.SpecialtyId);

            doctor.User.FullName = request.FullName.Trim();
            doctor.Specialty = specialty;
            doctor.Bio = request.Bio?.Trim();
            doctor.IsActive = request.IsActive;
            await db.SaveChangesAsync(ct);

            return new DoctorDto(doctor.Id, doctor.UserId, doctor.User.FullName, doctor.User.Email,
                specialty.Id, specialty.Name, doctor.Bio, doctor.IsActive);
        }
    }
}
