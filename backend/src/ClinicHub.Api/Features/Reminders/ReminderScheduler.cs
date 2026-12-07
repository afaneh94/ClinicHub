using System.ComponentModel.DataAnnotations;
using System.Globalization;
using ClinicHub.Api.Common.Messaging;
using ClinicHub.Api.Common.Time;
using ClinicHub.Api.Data;
using ClinicHub.Api.Domain;
using ClinicHub.Api.Domain.Events;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace ClinicHub.Api.Features.Reminders;

public sealed class ReminderOptions
{
    public const string SectionName = "Reminders";

    public bool Enabled { get; set; } = true;

    /// <summary>Send the reminder this many hours before the appointment starts.</summary>
    [Range(1, 168)]
    public int LeadHours { get; set; } = 24;

    [Range(1, 1440)]
    public int IntervalMinutes { get; set; } = 5;
}

/// <summary>
/// Finds scheduled appointments entering the reminder window and enqueues one AppointmentReminderDue
/// event each. Idempotent: the outbox deduplication key "appointment-reminder:{id}" is unique, so
/// re-running the job (or running it on several instances) never produces a second reminder.
/// Delivery itself happens through the outbox dispatcher.
/// </summary>
public sealed class ReminderScheduler(
    IServiceScopeFactory scopeFactory,
    IOptions<ReminderOptions> options,
    ILogger<ReminderScheduler> logger)
{
    private const string KeyPrefix = "appointment-reminder:";

    public static string DeduplicationKey(int appointmentId) =>
        KeyPrefix + appointmentId.ToString(CultureInfo.InvariantCulture);

    /// <summary>Returns the number of reminders enqueued.</summary>
    public async Task<int> EnqueueDueRemindersAsync(CancellationToken ct)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ClinicHubDbContext>();
        var outbox = scope.ServiceProvider.GetRequiredService<IOutbox>();
        var clock = scope.ServiceProvider.GetRequiredService<IClinicClock>();

        var now = clock.Now;
        var windowEnd = now.AddHours(options.Value.LeadHours);

        var dueIds = await db.Appointments
            .Where(a => a.Status == AppointmentStatus.Scheduled && a.StartTime > now && a.StartTime <= windowEnd)
            .Where(a => !db.OutboxMessages.Any(m => m.DeduplicationKey == KeyPrefix + a.Id))
            .OrderBy(a => a.StartTime)
            .Select(a => a.Id)
            .Take(500)
            .ToListAsync(ct);

        if (dueIds.Count == 0)
        {
            return 0;
        }

        foreach (var id in dueIds)
        {
            outbox.Enqueue(new AppointmentReminderDue(id), DeduplicationKey(id));
        }

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.IsUniqueConstraintViolation())
        {
            // Another instance enqueued some of these between our query and insert; the next run picks up the rest.
            logger.LogInformation("Reminder batch raced with another instance; will retry on the next run");
            return 0;
        }

        logger.LogInformation("Enqueued {Count} appointment reminders", dueIds.Count);
        return dueIds.Count;
    }
}

public sealed class ReminderJob(
    ReminderScheduler scheduler,
    TimeProvider timeProvider,
    IOptions<ReminderOptions> options,
    ILogger<ReminderJob> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(options.Value.IntervalMinutes), timeProvider);
        do
        {
            try
            {
                await scheduler.EnqueueDueRemindersAsync(stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError(ex, "Reminder scheduling run failed");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}

public static class ReminderSetup
{
    public static IServiceCollection AddAppointmentReminders(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<ReminderOptions>()
            .BindConfiguration(ReminderOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.AddSingleton<ReminderScheduler>();

        if (configuration.GetValue($"{ReminderOptions.SectionName}:Enabled", defaultValue: true))
        {
            services.AddHostedService<ReminderJob>();
        }
        return services;
    }
}
