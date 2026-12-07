namespace ClinicHub.Api.Domain;

/// <summary>
/// Append-only record of a sensitive action: who did what to which record, when, and under which
/// request (correlation id). Written in the same transaction as the change it describes.
/// </summary>
public class AuditLogEntry
{
    public long Id { get; set; }
    public DateTime OccurredAtUtc { get; set; }

    /// <summary>Null for actions performed by the system (background jobs).</summary>
    public int? UserId { get; set; }
    public string? UserRole { get; set; }

    public required string Action { get; set; }
    public required string EntityType { get; set; }
    public string? EntityId { get; set; }

    /// <summary>Short human-readable context. Never contains clinical content (e.g. visit notes).</summary>
    public string? Details { get; set; }
    public string? CorrelationId { get; set; }
}

public static class AuditActions
{
    public const string AppointmentBooked = "Appointment.Booked";
    public const string AppointmentCancelled = "Appointment.Cancelled";
    public const string AppointmentRescheduled = "Appointment.Rescheduled";
    public const string AppointmentOutcomeRecorded = "Appointment.OutcomeRecorded";
    public const string VisitNotesViewed = "VisitNotes.Viewed";
    public const string RefreshTokenReuseDetected = "Auth.RefreshTokenReuseDetected";
}
