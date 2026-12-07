namespace ClinicHub.Api.Domain;

/// <summary>Transactional outbox row; see docs/adr/0005-outbox-and-reminders.md.</summary>
public class OutboxMessage
{
    public long Id { get; set; }
    public required string Type { get; set; }
    public required string Payload { get; set; }
    public DateTime OccurredAtUtc { get; set; }
    public string? CorrelationId { get; set; }

    /// <summary>Optional idempotency key (unique when set), e.g. "reminder:42" so a reminder is enqueued once.</summary>
    public string? DeduplicationKey { get; set; }

    public int Attempts { get; set; }
    public DateTime NextAttemptAtUtc { get; set; }

    /// <summary>Lease taken by the dispatcher instance currently processing the message.</summary>
    public DateTime? LockedUntilUtc { get; set; }
    public DateTime? ProcessedAtUtc { get; set; }
    public string? LastError { get; set; }
}
