using Microsoft.Extensions.Options;

namespace ClinicHub.Api.Common.Messaging;

/// <summary>Hosted loop that drains the outbox on a fixed interval (PeriodicTimer, no overlapping runs).</summary>
public sealed class OutboxProcessor(
    OutboxDispatcher dispatcher,
    TimeProvider timeProvider,
    IOptions<OutboxOptions> options,
    ILogger<OutboxProcessor> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(options.Value.PollIntervalSeconds), timeProvider);
        do
        {
            try
            {
                // Keep draining while full batches come back, then wait for the next tick.
                while (await dispatcher.DispatchPendingAsync(stoppingToken) >= options.Value.BatchSize)
                {
                }
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                // e.g. database unavailable: log and try again on the next tick instead of killing the host.
                logger.LogError(ex, "Outbox dispatch cycle failed");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
