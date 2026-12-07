using System.Text.Json;
using ClinicHub.Api.Domain.Events;

namespace ClinicHub.Api.Common.Messaging;

/// <summary>Identity of the outbox message being handled; lets handlers make their side effects idempotent.</summary>
public sealed record OutboxEnvelope(long MessageId, string Type, int Attempt, string? CorrelationId);

/// <summary>Consumes one event type from the outbox. Delivery is at-least-once, so handlers must be idempotent.</summary>
public interface IOutboxMessageHandler
{
    string EventType { get; }

    Task HandleAsync(OutboxEnvelope envelope, string payload, CancellationToken ct);
}

public abstract class OutboxMessageHandler<TEvent> : IOutboxMessageHandler where TEvent : IDomainEvent
{
    public string EventType => Outbox.EventTypeName<TEvent>();

    public Task HandleAsync(OutboxEnvelope envelope, string payload, CancellationToken ct)
    {
        var domainEvent = JsonSerializer.Deserialize<TEvent>(payload, Outbox.SerializerOptions)
            ?? throw new InvalidOperationException($"Outbox message {envelope.MessageId} has an empty {EventType} payload.");
        return HandleAsync(envelope, domainEvent, ct);
    }

    protected abstract Task HandleAsync(OutboxEnvelope envelope, TEvent domainEvent, CancellationToken ct);
}
