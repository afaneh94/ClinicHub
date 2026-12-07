using System.Text.Json;
using ClinicHub.Api.Common.Observability;
using ClinicHub.Api.Common.Time;
using ClinicHub.Api.Data;
using ClinicHub.Api.Domain;
using ClinicHub.Api.Domain.Events;

namespace ClinicHub.Api.Common.Messaging;

public interface IOutbox
{
    /// <summary>
    /// Stages an event on the current DbContext; it is committed by the caller's SaveChanges, so the
    /// event exists if and only if the business change was committed.
    /// </summary>
    void Enqueue<TEvent>(TEvent domainEvent, string? deduplicationKey = null) where TEvent : IDomainEvent;
}

public sealed class Outbox(ClinicHubDbContext db, IClinicClock clock, IHttpContextAccessor httpContextAccessor) : IOutbox
{
    internal static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);

    public void Enqueue<TEvent>(TEvent domainEvent, string? deduplicationKey = null) where TEvent : IDomainEvent
    {
        var now = clock.UtcNow;
        db.OutboxMessages.Add(new OutboxMessage
        {
            Type = EventTypeName<TEvent>(),
            Payload = JsonSerializer.Serialize(domainEvent, SerializerOptions),
            OccurredAtUtc = now,
            NextAttemptAtUtc = now,
            DeduplicationKey = deduplicationKey,
            CorrelationId = httpContextAccessor.HttpContext?.GetCorrelationId()
        });
    }

    public static string EventTypeName<TEvent>() => typeof(TEvent).Name;
}
