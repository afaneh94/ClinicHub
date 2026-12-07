using System.Diagnostics;
using ClinicHub.Api.Common.Observability;
using ClinicHub.Api.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace ClinicHub.Api.Common.Messaging;

/// <summary>
/// Claims due outbox messages and hands them to their handlers. Safe to run in several instances at once:
/// claiming is a single UPDATE over rows read WITH (UPDLOCK, READPAST), so concurrent dispatchers skip each
/// other's rows instead of blocking, and a time-limited lease (not a long transaction) marks ownership while
/// the handler runs. A crashed instance's lease simply expires and the message is retried.
/// </summary>
public sealed class OutboxDispatcher(
    IServiceScopeFactory scopeFactory,
    TimeProvider timeProvider,
    IOptions<OutboxOptions> options,
    ClinicMetrics metrics,
    ILogger<OutboxDispatcher> logger)
{
    private static readonly TimeSpan MaxRetryDelay = TimeSpan.FromHours(1);

    private sealed record ClaimedMessage(long Id, string Type, string Payload, int Attempts, string? CorrelationId);

    /// <summary>Processes one batch of due messages and returns how many were claimed.</summary>
    public async Task<int> DispatchPendingAsync(CancellationToken ct)
    {
        var batch = await ClaimBatchAsync(ct);
        foreach (var message in batch)
        {
            await DispatchAsync(message, ct);
        }
        return batch.Count;
    }

    private async Task<List<ClaimedMessage>> ClaimBatchAsync(CancellationToken ct)
    {
        var settings = options.Value;
        var now = timeProvider.GetUtcNow().UtcDateTime;
        var leaseUntil = now.AddSeconds(settings.LeaseSeconds);

        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ClinicHubDbContext>();

        return await db.Database.SqlQuery<ClaimedMessage>($"""
            WITH due AS (
                SELECT TOP ({settings.BatchSize}) *
                FROM dbo.OutboxMessages WITH (UPDLOCK, READPAST, ROWLOCK)
                WHERE ProcessedAtUtc IS NULL
                  AND Attempts < {settings.MaxAttempts}
                  AND NextAttemptAtUtc <= {now}
                  AND (LockedUntilUtc IS NULL OR LockedUntilUtc < {now})
                ORDER BY Id
            )
            UPDATE due
            SET LockedUntilUtc = {leaseUntil}, Attempts = Attempts + 1
            OUTPUT inserted.Id, inserted.Type, inserted.Payload, inserted.Attempts, inserted.CorrelationId
            """).ToListAsync(ct);
    }

    private async Task DispatchAsync(ClaimedMessage message, CancellationToken ct)
    {
        using var activity = ClinicDiagnostics.ActivitySource.StartActivity($"outbox dispatch {message.Type}", ActivityKind.Consumer);
        activity?.SetTag("messaging.system", "outbox");
        activity?.SetTag("messaging.message.id", message.Id);
        activity?.SetTag("correlation.id", message.CorrelationId);
        using var logScope = logger.BeginScope(new Dictionary<string, object?>
        {
            ["OutboxMessageId"] = message.Id,
            ["CorrelationId"] = message.CorrelationId
        });

        // Each message gets its own scope (and DbContext) so a failing handler cannot leak tracked state.
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ClinicHubDbContext>();
        var handlers = scope.ServiceProvider.GetServices<IOutboxMessageHandler>()
            .Where(h => h.EventType == message.Type)
            .ToList();

        try
        {
            if (handlers.Count == 0)
            {
                throw new InvalidOperationException($"No handler is registered for outbox message type '{message.Type}'.");
            }

            var envelope = new OutboxEnvelope(message.Id, message.Type, message.Attempts, message.CorrelationId);
            foreach (var handler in handlers)
            {
                await handler.HandleAsync(envelope, message.Payload, ct);
            }

            var processedAt = timeProvider.GetUtcNow().UtcDateTime;
            await db.OutboxMessages.Where(m => m.Id == message.Id).ExecuteUpdateAsync(s => s
                .SetProperty(m => m.ProcessedAtUtc, processedAt)
                .SetProperty(m => m.LockedUntilUtc, (DateTime?)null)
                .SetProperty(m => m.LastError, (string?)null), ct);

            metrics.OutboxMessageProcessed(message.Type);
            logger.LogInformation("Dispatched outbox message {OutboxMessageId} ({Type}) on attempt {Attempt}",
                message.Id, message.Type, message.Attempts);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            activity?.SetStatus(ActivityStatusCode.Error, ex.Message);
            await RecordFailureAsync(db, message, ex, ct);
        }
    }

    private async Task RecordFailureAsync(ClinicHubDbContext db, ClaimedMessage message, Exception exception, CancellationToken ct)
    {
        var settings = options.Value;
        var parked = message.Attempts >= settings.MaxAttempts;
        var delay = TimeSpan.FromSeconds(settings.RetryBaseDelaySeconds * Math.Pow(2, message.Attempts - 1));
        var nextAttempt = timeProvider.GetUtcNow().UtcDateTime + (delay > MaxRetryDelay ? MaxRetryDelay : delay);
        var error = $"{exception.GetType().Name}: {exception.Message}";
        error = error.Length > 2000 ? error[..2000] : error;

        await db.OutboxMessages.Where(m => m.Id == message.Id).ExecuteUpdateAsync(s => s
            .SetProperty(m => m.LockedUntilUtc, (DateTime?)null)
            .SetProperty(m => m.NextAttemptAtUtc, nextAttempt)
            .SetProperty(m => m.LastError, error), ct);

        metrics.OutboxMessageFailed(message.Type, parked);
        if (parked)
        {
            logger.LogError(exception, "Outbox message {OutboxMessageId} ({Type}) failed {Attempts} times and is parked",
                message.Id, message.Type, message.Attempts);
        }
        else
        {
            logger.LogWarning(exception, "Outbox message {OutboxMessageId} ({Type}) failed on attempt {Attempt}; retrying at {NextAttemptAtUtc:o}",
                message.Id, message.Type, message.Attempts, nextAttempt);
        }
    }
}
