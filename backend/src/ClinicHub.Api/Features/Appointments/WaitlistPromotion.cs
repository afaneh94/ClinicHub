using ClinicHub.Api.Common.Messaging;
using ClinicHub.Api.Common.Time;
using ClinicHub.Api.Data;
using ClinicHub.Api.Domain;
using ClinicHub.Api.Domain.Events;
using Microsoft.EntityFrameworkCore;

namespace ClinicHub.Api.Features.Appointments;

/// <summary>
/// When a future appointment is released (cancelled or moved away), notify the patient who has waited
/// longest for that doctor and day. Changes are staged on the context so they commit together with the
/// cancellation; the notification itself goes through the outbox.
/// </summary>
public sealed class WaitlistPromotion(ClinicHubDbContext db, IOutbox outbox, IClinicClock clock)
{
    public async Task NotifyNextInLineAsync(Appointment released, CancellationToken ct)
    {
        if (released.StartTime <= clock.Now)
        {
            return;
        }

        var date = DateOnly.FromDateTime(released.StartTime);
        var next = await db.WaitlistEntries
            .Where(w => w.DoctorId == released.DoctorId
                        && w.Date == date
                        && w.Status == WaitlistStatus.Waiting
                        && w.PatientId != released.PatientId)
            .OrderBy(w => w.CreatedAtUtc).ThenBy(w => w.Id)
            .FirstOrDefaultAsync(ct);
        if (next is null)
        {
            return;
        }

        next.Status = WaitlistStatus.Notified;
        next.NotifiedAtUtc = clock.UtcNow;
        outbox.Enqueue(new WaitlistSlotOpened(next.Id, released.StartTime));
    }
}
