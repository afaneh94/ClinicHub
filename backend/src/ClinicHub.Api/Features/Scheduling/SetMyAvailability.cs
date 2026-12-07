using ClinicHub.Api.Common.Handlers;
using ClinicHub.Api.Data;
using ClinicHub.Api.Domain;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace ClinicHub.Api.Features.Scheduling;

/// <summary>Replaces a doctor's whole weekly schedule in one request (simple, idempotent PUT semantics).</summary>
public static class SetMyAvailability
{
    public sealed record Request(IReadOnlyList<AvailabilityWindowDto> Windows);

    public sealed class Validator : AbstractValidator<Request>
    {
        public Validator()
        {
            RuleFor(r => r.Windows).NotNull();
            RuleForEach(r => r.Windows).ChildRules(window =>
            {
                window.RuleFor(w => w.DayOfWeek).IsInEnum();
                window.RuleFor(w => w.SlotMinutes).InclusiveBetween(5, 240);
                window.RuleFor(w => w.EndTime).GreaterThan(w => w.StartTime)
                    .WithMessage("End time must be after start time.");
                window.RuleFor(w => w)
                    .Must(w => (w.EndTime - w.StartTime).TotalMinutes >= w.SlotMinutes)
                    .WithName("Window")
                    .WithMessage("The window must be long enough for at least one slot.")
                    .When(w => w.EndTime > w.StartTime);
            });
            RuleFor(r => r.Windows)
                .Must(NotOverlap)
                .WithMessage("Windows on the same day must not overlap.")
                .When(r => r.Windows is not null);
        }

        private static bool NotOverlap(IReadOnlyList<AvailabilityWindowDto> windows) =>
            windows.GroupBy(w => w.DayOfWeek).All(day =>
            {
                var ordered = day.OrderBy(w => w.StartTime).ToList();
                return ordered.Zip(ordered.Skip(1)).All(pair => pair.First.EndTime <= pair.Second.StartTime);
            });
    }

    public sealed class Handler(ClinicHubDbContext db) : IHandler
    {
        public async Task<IReadOnlyList<AvailabilityWindowDto>> HandleAsync(int doctorId, Request request, CancellationToken ct)
        {
            var existing = await db.DoctorAvailability.Where(a => a.DoctorId == doctorId).ToListAsync(ct);
            db.DoctorAvailability.RemoveRange(existing);

            db.DoctorAvailability.AddRange(request.Windows.Select(w => new DoctorAvailability
            {
                DoctorId = doctorId,
                DayOfWeek = w.DayOfWeek,
                StartTime = w.StartTime,
                EndTime = w.EndTime,
                SlotMinutes = w.SlotMinutes
            }));

            await db.SaveChangesAsync(ct);

            return request.Windows.OrderBy(w => w.DayOfWeek).ThenBy(w => w.StartTime).ToList();
        }
    }
}
