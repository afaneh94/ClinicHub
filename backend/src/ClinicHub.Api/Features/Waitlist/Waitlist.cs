using ClinicHub.Api.Common.Errors;
using ClinicHub.Api.Common.Handlers;
using ClinicHub.Api.Common.Observability;
using ClinicHub.Api.Common.Time;
using ClinicHub.Api.Data;
using ClinicHub.Api.Domain;
using ClinicHub.Api.Domain.Scheduling;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace ClinicHub.Api.Features.Waitlist;

public sealed record WaitlistEntryDto(int Id, int DoctorId, string DoctorName, DateOnly Date, WaitlistStatus Status, DateTime CreatedAtUtc);

public static class JoinWaitlist
{
    public sealed record Request(int DoctorId, DateOnly Date);

    public sealed class Validator : AbstractValidator<Request>
    {
        public Validator() => RuleFor(r => r.DoctorId).GreaterThan(0);
    }

    public sealed class Handler(ClinicHubDbContext db, IClinicClock clock, ClinicMetrics metrics) : IHandler
    {
        public async Task<WaitlistEntryDto> HandleAsync(int patientId, Request request, CancellationToken ct)
        {
            var doctorName = await db.Doctors
                .Where(d => d.Id == request.DoctorId && d.IsActive)
                .Select(d => d.User.FullName)
                .FirstOrDefaultAsync(ct)
                ?? throw new NotFoundException("Doctor", request.DoctorId);

            var today = clock.Today;
            if (request.Date < today || request.Date > today.AddDays(BookingPolicy.HorizonDays))
            {
                throw new BusinessRuleException($"You can join the waitlist for today up to {BookingPolicy.HorizonDays} days ahead.");
            }

            if (await db.WaitlistEntries.AnyAsync(w => w.DoctorId == request.DoctorId && w.PatientId == patientId
                                                      && w.Date == request.Date && w.Status == WaitlistStatus.Waiting, ct))
            {
                throw new ConflictException("You are already on the waitlist for this doctor and day.");
            }

            var entry = new WaitlistEntry
            {
                DoctorId = request.DoctorId,
                PatientId = patientId,
                Date = request.Date,
                CreatedAtUtc = clock.UtcNow
            };
            db.WaitlistEntries.Add(entry);
            await db.SaveChangesAsync(ct); // a concurrent duplicate hits the filtered unique index -> 409
            metrics.WaitlistJoined();

            return new WaitlistEntryDto(entry.Id, entry.DoctorId, doctorName, entry.Date, entry.Status, entry.CreatedAtUtc);
        }
    }
}

public static class GetMyWaitlist
{
    public sealed class Handler(ClinicHubDbContext db, IClinicClock clock) : IHandler
    {
        public async Task<IReadOnlyList<WaitlistEntryDto>> HandleAsync(int patientId, CancellationToken ct)
        {
            var today = clock.Today;
            return await db.WaitlistEntries
                .AsNoTracking()
                .Where(w => w.PatientId == patientId && w.Date >= today && w.Status != WaitlistStatus.Removed)
                .OrderBy(w => w.Date).ThenBy(w => w.Id)
                .Select(w => new WaitlistEntryDto(w.Id, w.DoctorId, w.Doctor.User.FullName, w.Date, w.Status, w.CreatedAtUtc))
                .ToListAsync(ct);
        }
    }
}

public static class LeaveWaitlist
{
    public sealed class Handler(ClinicHubDbContext db) : IHandler
    {
        public async Task HandleAsync(int patientId, int entryId, CancellationToken ct)
        {
            var entry = await db.WaitlistEntries.FirstOrDefaultAsync(w => w.Id == entryId && w.PatientId == patientId, ct)
                ?? throw new NotFoundException("Waitlist entry", entryId);

            entry.Status = WaitlistStatus.Removed;
            await db.SaveChangesAsync(ct);
        }
    }
}
