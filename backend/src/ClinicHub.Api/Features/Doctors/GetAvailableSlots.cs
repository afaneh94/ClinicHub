using ClinicHub.Api.Common.Errors;
using ClinicHub.Api.Common.Handlers;
using ClinicHub.Api.Common.Scheduling;
using ClinicHub.Api.Common.Time;
using ClinicHub.Api.Data;
using ClinicHub.Api.Domain.Scheduling;
using Microsoft.EntityFrameworkCore;

namespace ClinicHub.Api.Features.Doctors;

public static class GetAvailableSlots
{
    public sealed record Response(int DoctorId, DateOnly Date, IReadOnlyList<TimeSlot> Slots);

    public sealed class Handler(ClinicHubDbContext db, SlotAvailabilityService slots, IClinicClock clock) : IHandler
    {
        public async Task<Response> HandleAsync(int doctorId, DateOnly date, CancellationToken ct)
        {
            if (!await db.Doctors.AnyAsync(d => d.Id == doctorId && d.IsActive, ct))
            {
                throw new NotFoundException("Doctor", doctorId);
            }

            var today = clock.Today;
            if (date < today || date > today.AddDays(BookingPolicy.HorizonDays))
            {
                return new Response(doctorId, date, []);
            }

            return new Response(doctorId, date, await slots.GetAvailableSlotsAsync(doctorId, date, ct));
        }
    }
}
