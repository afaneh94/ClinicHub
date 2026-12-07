namespace ClinicHub.Api.Domain;

/// <summary>An in-app notification (the "inbox" a user sees in the UI).</summary>
public class Notification
{
    public long Id { get; set; }
    public int UserId { get; set; }
    public required string Title { get; set; }
    public required string Message { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? ReadAtUtc { get; set; }

    /// <summary>Outbox message that produced it; unique per user, which makes redelivery of a message harmless.</summary>
    public long? SourceMessageId { get; set; }

    public User User { get; set; } = null!;
}
