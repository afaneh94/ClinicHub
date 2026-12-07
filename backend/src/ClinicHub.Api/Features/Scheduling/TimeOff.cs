using ClinicHub.Api.Common.Errors;
using ClinicHub.Api.Common.Handlers;
using ClinicHub.Api.Common.Time;
using ClinicHub.Api.Data;
using ClinicHub.Api.Domain;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace ClinicHub.Api.Features.Scheduling;

public static class GetMyTimeOff
{
    public sealed class Handler(ClinicHubDbContext db, IClinicClock clock) : IHandler
    {
        public async Task<IReadOnlyList<TimeOffDto>> HandleAsync(int doctorId, CancellationToken ct)
        {
            var today = clock.Today;
            return await db.DoctorTimeOff
                .AsNoTracking()
                .Where(t => t.DoctorId == doctorId && t.EndDate >= today)
                .OrderBy(t => t.StartDate)
                .Select(t => new TimeOffDto(t.Id, t.StartDate, t.EndDate, t.Reason))
                .ToListAsync(ct);
        }
    }
}

public static class AddTimeOff
{
    public sealed record Request(DateOnly StartDate, DateOnly EndDate, string? Reason);

    /// <param name="ExistingAppointments">Scheduled appointments that fall inside the new block and may need rescheduling.</param>
    public sealed record Response(TimeOffDto TimeOff, int ExistingAppointments);

    public sealed class Validator : AbstractValidator<Request>
    {
        public Validator()
        {
            RuleFor(r => r.EndDate).GreaterThanOrEqualTo(r => r.StartDate)
                .WithMessage("End date must be on or after the start date.");
            RuleFor(r => r.Reason).MaximumLength(200);
        }
    }

    public sealed class Handler(ClinicHubDbContext db, IClinicClock clock) : IHandler
    {
        public async Task<Response> HandleAsync(int doctorId, Request request, CancellationToken ct)
        {
            if (request.StartDate < clock.Today)
            {
                throw new BusinessRuleException("Time off cannot start in the past.");
            }

            var entity = new DoctorTimeOff
            {
                DoctorId = doctorId,
                StartDate = request.StartDate,
                EndDate = request.EndDate,
                Reason = request.Reason?.Trim()
            };
            db.DoctorTimeOff.Add(entity);
            await db.SaveChangesAsync(ct);

            var from = request.StartDate.ToDateTime(TimeOnly.MinValue);
            var to = request.EndDate.AddDays(1).ToDateTime(TimeOnly.MinValue);
            var affected = await db.Appointments.CountAsync(a =>
                a.DoctorId == doctorId &&
                a.Status == AppointmentStatus.Scheduled &&
                a.StartTime >= from && a.StartTime < to, ct);

            return new Response(new TimeOffDto(entity.Id, entity.StartDate, entity.EndDate, entity.Reason), affected);
        }
    }
}

public static class RemoveTimeOff
{
    public sealed class Handler(ClinicHubDbContext db) : IHandler
    {
        public async Task HandleAsync(int doctorId, int timeOffId, CancellationToken ct)
        {
            var entity = await db.DoctorTimeOff.FirstOrDefaultAsync(t => t.Id == timeOffId && t.DoctorId == doctorId, ct)
                ?? throw new NotFoundException("Time off", timeOffId);

            db.DoctorTimeOff.Remove(entity);
            await db.SaveChangesAsync(ct);
        }
    }
}
