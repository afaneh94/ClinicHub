using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace ClinicHub.Api.Common.Observability;

/// <summary>
/// Business metrics exported through OpenTelemetry (meter "ClinicHub"). Tags are deliberately
/// low-cardinality (no user or doctor ids) so they are safe for any metrics backend.
/// </summary>
public sealed class ClinicMetrics
{
    public const string MeterName = "ClinicHub";

    private readonly Counter<long> _booked;
    private readonly Counter<long> _cancelled;
    private readonly Counter<long> _rescheduled;
    private readonly Counter<long> _waitlistJoined;
    private readonly Counter<long> _bookingConflicts;
    private readonly Counter<long> _outboxProcessed;
    private readonly Counter<long> _outboxFailed;
    private readonly Counter<long> _notificationsSent;

    public ClinicMetrics(IMeterFactory meterFactory)
    {
        var meter = meterFactory.Create(MeterName);

        _booked = meter.CreateCounter<long>("clinichub.appointments.booked", "{appointment}", "Appointments booked.");
        _cancelled = meter.CreateCounter<long>("clinichub.appointments.cancelled", "{appointment}",
            "Appointments cancelled, tagged with who cancelled (patient/admin).");
        _rescheduled = meter.CreateCounter<long>("clinichub.appointments.rescheduled", "{appointment}", "Appointments moved to another slot.");
        _waitlistJoined = meter.CreateCounter<long>("clinichub.waitlist.joined", "{entry}", "Patients joining a waitlist.");
        _bookingConflicts = meter.CreateCounter<long>("clinichub.booking.conflicts", "{conflict}",
            "Booking attempts rejected because the slot was taken; 'detected_by' tells whether the application check or the unique index caught it.");
        _outboxProcessed = meter.CreateCounter<long>("clinichub.outbox.processed", "{message}", "Outbox messages dispatched successfully.");
        _outboxFailed = meter.CreateCounter<long>("clinichub.outbox.failed", "{message}",
            "Outbox dispatch failures; parked=true when the message exhausted its retries.");
        _notificationsSent = meter.CreateCounter<long>("clinichub.notifications.sent", "{notification}", "Notifications delivered (simulated).");
    }

    public void AppointmentBooked() => _booked.Add(1);

    public void AppointmentCancelled(string cancelledBy) =>
        _cancelled.Add(1, new KeyValuePair<string, object?>("cancelled_by", cancelledBy));

    public void AppointmentRescheduled() => _rescheduled.Add(1);

    public void WaitlistJoined() => _waitlistJoined.Add(1);

    public void BookingConflict(string detectedBy) =>
        _bookingConflicts.Add(1, new KeyValuePair<string, object?>("detected_by", detectedBy));

    public void OutboxMessageProcessed(string type) =>
        _outboxProcessed.Add(1, new KeyValuePair<string, object?>("type", type));

    public void OutboxMessageFailed(string type, bool parked) =>
        _outboxFailed.Add(1, new KeyValuePair<string, object?>("type", type), new KeyValuePair<string, object?>("parked", parked));

    public void NotificationSent(string kind) =>
        _notificationsSent.Add(1, new KeyValuePair<string, object?>("kind", kind));
}

/// <summary>Activity source for custom spans (background jobs have no incoming request to hang off).</summary>
public static class ClinicDiagnostics
{
    public const string ActivitySourceName = "ClinicHub";

    public static readonly ActivitySource ActivitySource = new(ActivitySourceName);
}
