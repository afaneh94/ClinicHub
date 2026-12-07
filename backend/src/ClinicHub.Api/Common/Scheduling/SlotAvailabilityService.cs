using ClinicHub.Api.Common.Time;
using ClinicHub.Api.Data;
using ClinicHub.Api.Domain;
using ClinicHub.Api.Domain.Scheduling;
using Microsoft.EntityFrameworkCore;

namespace ClinicHub.Api.Common.Scheduling;

/// <summary>
/// Loads the inputs for <see cref="SlotCalculator"/> from the database for one doctor and date.
/// Shared by the Doctors slice (listing free slots) and the Appointments slice (validating a booking),
/// so it lives outside both slices.
/// </summary>
public sealed class SlotAvailabilityService(ClinicHubDbContext db, IClinicClock clock)
{
    public async Task<IReadOnlyList<TimeSlot>> GetAvailableSlotsAsync(int doctorId, DateOnly date, CancellationToken ct)
    {
        var dayOfWeek = date.DayOfWeek;
        var dayStart = date.ToDateTime(TimeOnly.MinValue);
        var dayEnd = dayStart.AddDays(1);

        var windows = await db.DoctorAvailability
            .AsNoTracking()
            .Where(a => a.DoctorId == doctorId && a.DayOfWeek == dayOfWeek)
            .Select(a => new AvailabilityWindow(a.DayOfWeek, a.StartTime, a.EndTime, a.SlotMinutes))
            .ToListAsync(ct);

        if (windows.Count == 0)
        {
            return [];
        }

        var blocked = await db.DoctorTimeOff
            .AsNoTracking()
            .Where(t => t.DoctorId == doctorId && t.StartDate <= date && t.EndDate >= date)
            .Select(t => new BlockedDateRange(t.StartDate, t.EndDate))
            .ToListAsync(ct);

        var booked = await db.Appointments
            .AsNoTracking()
            .Where(a => a.DoctorId == doctorId
                        && a.Status != AppointmentStatus.Cancelled
                        && a.StartTime < dayEnd
                        && a.EndTime > dayStart)
            .Select(a => new BookedInterval(a.StartTime, a.EndTime))
            .ToListAsync(ct);

        return SlotCalculator.GetAvailableSlots(date, windows, blocked, booked, clock.Now);
    }
}
