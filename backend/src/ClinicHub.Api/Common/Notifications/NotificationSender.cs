using ClinicHub.Api.Common.Messaging;
using ClinicHub.Api.Common.Observability;
using ClinicHub.Api.Common.Time;
using ClinicHub.Api.Data;
using ClinicHub.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace ClinicHub.Api.Common.Notifications;

public interface INotificationSender
{
    Task SendAsync(OutboxEnvelope source, int userId, string kind, string title, string message, CancellationToken ct);
}

/// <summary>
/// Demo delivery channel: "sends" email/SMS by writing a log line and stores an in-app notification.
/// A real implementation would call an email/SMS provider here; it sits behind the outbox, so provider
/// outages turn into retries instead of failed bookings.
/// </summary>
public sealed class SimulatedNotificationSender(
    ClinicHubDbContext db,
    IClinicClock clock,
    ClinicMetrics metrics,
    ILogger<SimulatedNotificationSender> logger) : INotificationSender
{
    public async Task SendAsync(OutboxEnvelope source, int userId, string kind, string title, string message, CancellationToken ct)
    {
        // At-least-once delivery: a redelivered outbox message must not notify the user twice.
        if (await db.Notifications.AnyAsync(n => n.SourceMessageId == source.MessageId && n.UserId == userId, ct))
        {
            logger.LogInformation("Notification for outbox message {OutboxMessageId} already delivered to user {UserId}; skipping",
                source.MessageId, userId);
            return;
        }

        // Log identifiers only - names, contact details and appointment content stay out of the logs.
        logger.LogInformation("Simulated email/SMS '{Kind}' sent to user {UserId}", kind, userId);

        db.Notifications.Add(new Notification
        {
            UserId = userId,
            Title = title,
            Message = message,
            CreatedAtUtc = clock.UtcNow,
            SourceMessageId = source.MessageId
        });
        await db.SaveChangesAsync(ct);
        metrics.NotificationSent(kind);
    }
}
