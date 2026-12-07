using System.Net.Http.Json;
using ClinicHub.Api.Domain;
using ClinicHub.Api.Features.Reminders;
using ClinicHub.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ClinicHub.IntegrationTests.Features;

public sealed class OutboxAndRemindersTests(ClinicHubApiFactory factory) : IntegrationTest(factory)
{
    [Fact]
    public async Task Booking_produces_a_confirmation_once_the_outbox_is_dispatched()
    {
        var doctor = await CreateDoctorAsync("Dr. Confirm");
        var patient = await CreateUserAsync(UserRole.Patient);
        await ClientFor(patient).PostAsJsonAsync("/api/v1/appointments", new { doctorId = doctor.Id, startTime = At(Monday, 11) }, Json);

        Assert.Empty(await WithDbAsync(db => db.Notifications.ToListAsync()));
        await DrainOutboxAsync();

        var message = await WithDbAsync(db => db.OutboxMessages.SingleAsync());
        Assert.NotNull(message.ProcessedAtUtc);
        Assert.Equal(1, message.Attempts);
        var notification = await WithDbAsync(db => db.Notifications.SingleAsync());
        Assert.Equal(patient.Id, notification.UserId);
        Assert.Contains("Dr. Confirm", notification.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Failing_messages_are_retried_with_backoff_and_parked_after_max_attempts()
    {
        await WithDbAsync(async db =>
        {
            var now = Clock.GetUtcNow().UtcDateTime;
            db.OutboxMessages.Add(new OutboxMessage { Type = "UnknownEvent", Payload = "{}", OccurredAtUtc = now, NextAttemptAtUtc = now });
            await db.SaveChangesAsync();
        });

        Assert.Equal(1, await DispatchOutboxAsync());
        var failed = await WithDbAsync(db => db.OutboxMessages.SingleAsync());
        Assert.Equal(1, failed.Attempts);
        Assert.Null(failed.ProcessedAtUtc);
        Assert.Contains("No handler", failed.LastError, StringComparison.Ordinal);
        Assert.True(failed.NextAttemptAtUtc > Clock.GetUtcNow().UtcDateTime);

        Assert.Equal(0, await DispatchOutboxAsync()); // backing off: not due yet

        for (var attempt = 2; attempt <= 5; attempt++)
        {
            Clock.Advance(TimeSpan.FromHours(1));
            Assert.Equal(1, await DispatchOutboxAsync());
        }

        Clock.Advance(TimeSpan.FromHours(1));
        Assert.Equal(0, await DispatchOutboxAsync()); // parked after MaxAttempts (5)
        Assert.Equal(5, (await WithDbAsync(db => db.OutboxMessages.SingleAsync())).Attempts);
    }

    [Fact]
    public async Task Concurrent_dispatchers_process_every_message_exactly_once()
    {
        var doctor = await CreateDoctorAsync();
        var patients = new List<User>();
        for (var i = 0; i < 6; i++)
        {
            patients.Add(await CreateUserAsync(UserRole.Patient));
        }
        var dates = Enumerable.Range(1, 4).Select(d => Monday.AddDays(d)).ToList();
        var slots = dates.SelectMany(d => new[] { At(d, 9), At(d, 10), At(d, 11) }).Take(patients.Count * 2).ToList();
        for (var i = 0; i < slots.Count; i++)
        {
            var response = await ClientFor(patients[i % patients.Count])
                .PostAsJsonAsync("/api/v1/appointments", new { doctorId = doctor.Id, startTime = slots[i] }, Json);
            response.EnsureSuccessStatusCode();
        }

        // Three "instances" (batch size 3 in tests) compete for 12 messages.
        await Task.WhenAll(Enumerable.Range(0, 3).Select(_ => Task.Run(DrainOutboxAsync)));

        var messages = await WithDbAsync(db => db.OutboxMessages.ToListAsync());
        Assert.Equal(slots.Count, messages.Count);
        Assert.All(messages, m =>
        {
            Assert.NotNull(m.ProcessedAtUtc);
            Assert.Equal(1, m.Attempts); // never claimed twice
        });
        Assert.Equal(slots.Count, await WithDbAsync(db => db.Notifications.CountAsync()));
    }

    [Fact]
    public async Task Reminders_are_enqueued_once_for_appointments_within_24_hours()
    {
        var doctor = await CreateDoctorAsync();
        var patient = await CreateUserAsync(UserRole.Patient);
        var tomorrowMorning = await CreateAppointmentAsync(doctor, patient, At(Monday.AddDays(1), 9));
        await CreateAppointmentAsync(doctor, patient, At(Monday.AddDays(2), 9));                                   // too far ahead
        await CreateAppointmentAsync(doctor, patient, At(Monday.AddDays(1), 10), AppointmentStatus.Cancelled); // cancelled
        Clock.Set(new DateTimeOffset(At(Monday, 10), TimeSpan.Zero)); // window: Mon 10:00 .. Tue 10:00
        var scheduler = Factory.Services.GetRequiredService<ReminderScheduler>();

        Assert.Equal(1, await scheduler.EnqueueDueRemindersAsync(CancellationToken.None));
        Assert.Equal(0, await scheduler.EnqueueDueRemindersAsync(CancellationToken.None)); // idempotent

        var message = await WithDbAsync(db => db.OutboxMessages.SingleAsync());
        Assert.Equal(ReminderScheduler.DeduplicationKey(tomorrowMorning.Id), message.DeduplicationKey);

        await DrainOutboxAsync();
        var reminder = await WithDbAsync(db => db.Notifications.SingleAsync());
        Assert.Equal("Appointment reminder", reminder.Title);
    }

    [Fact]
    public async Task A_reminder_for_an_appointment_cancelled_in_the_meantime_is_not_sent()
    {
        var doctor = await CreateDoctorAsync();
        var patient = await CreateUserAsync(UserRole.Patient);
        var appointment = await CreateAppointmentAsync(doctor, patient, At(Monday.AddDays(1), 9));
        Clock.Set(new DateTimeOffset(At(Monday, 10), TimeSpan.Zero));
        await Factory.Services.GetRequiredService<ReminderScheduler>().EnqueueDueRemindersAsync(CancellationToken.None);

        await WithDbAsync(db => db.Appointments.Where(a => a.Id == appointment.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(a => a.Status, AppointmentStatus.Cancelled)));
        await DrainOutboxAsync();

        Assert.Empty(await WithDbAsync(db => db.Notifications.ToListAsync()));
        Assert.NotNull((await WithDbAsync(db => db.OutboxMessages.SingleAsync())).ProcessedAtUtc);
    }
}
