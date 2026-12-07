using System.Net;
using System.Net.Http.Json;
using ClinicHub.Api.Domain;
using ClinicHub.Api.Features.Appointments;
using ClinicHub.Api.Features.Notifications;
using ClinicHub.Api.Features.Waitlist;
using ClinicHub.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace ClinicHub.IntegrationTests.Features;

public sealed class RescheduleAndWaitlistTests(ClinicHubApiFactory factory) : IntegrationTest(factory)
{
    private static readonly DateOnly Tuesday = Monday.AddDays(1);

    private static Task<HttpResponseMessage> RescheduleAsync(HttpClient client, int appointmentId, DateTime start) =>
        client.PostAsJsonAsync($"/api/v1/appointments/{appointmentId}/reschedule", new { startTime = start }, Json);

    [Fact]
    public async Task Reschedule_books_the_new_slot_and_cancels_the_old_one_atomically()
    {
        var doctor = await CreateDoctorAsync();
        var patient = await CreateUserAsync(UserRole.Patient);
        var original = await CreateAppointmentAsync(doctor, patient, At(Tuesday, 9));

        var response = await RescheduleAsync(ClientFor(patient), original.Id, At(Tuesday, 11));
        await DrainOutboxAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var moved = await ReadAsync<AppointmentDto>(response);
        var rows = await WithDbAsync(db => db.Appointments.OrderBy(a => a.Id).ToListAsync());
        Assert.Collection(rows,
            old => Assert.Equal(AppointmentStatus.Cancelled, old.Status),
            created =>
            {
                Assert.Equal(moved.Id, created.Id);
                Assert.Equal(At(Tuesday, 11), created.StartTime);
                Assert.Equal(original.Id, created.RescheduledFromAppointmentId);
            });
        var notification = await WithDbAsync(db => db.Notifications.SingleAsync(n => n.UserId == patient.Id));
        Assert.Equal("Appointment rescheduled", notification.Title);
    }

    [Fact]
    public async Task Reschedule_to_a_taken_slot_leaves_the_original_untouched()
    {
        var doctor = await CreateDoctorAsync();
        var patient = await CreateUserAsync(UserRole.Patient);
        var original = await CreateAppointmentAsync(doctor, patient, At(Tuesday, 9));
        await CreateAppointmentAsync(doctor, await CreateUserAsync(UserRole.Patient), At(Tuesday, 11));

        var response = await RescheduleAsync(ClientFor(patient), original.Id, At(Tuesday, 11));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var status = await WithDbAsync(db => db.Appointments.Where(a => a.Id == original.Id).Select(a => a.Status).SingleAsync());
        Assert.Equal(AppointmentStatus.Scheduled, status);
    }

    [Fact]
    public async Task Reschedule_inside_the_cancellation_cutoff_is_rejected()
    {
        var doctor = await CreateDoctorAsync();
        var patient = await CreateUserAsync(UserRole.Patient);
        var original = await CreateAppointmentAsync(doctor, patient, At(Monday, 9, 30));

        var response = await RescheduleAsync(ClientFor(patient), original.Id, At(Monday, 11));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
    }

    [Fact]
    public async Task Cancelling_notifies_the_first_patient_on_the_waitlist_through_the_outbox()
    {
        var doctor = await CreateDoctorAsync();
        var booker = await CreateUserAsync(UserRole.Patient);
        var firstInLine = await CreateUserAsync(UserRole.Patient);
        var secondInLine = await CreateUserAsync(UserRole.Patient);
        var appointment = await CreateAppointmentAsync(doctor, booker, At(Tuesday, 10));

        var join = await ClientFor(firstInLine).PostAsJsonAsync("/api/v1/waitlist", new { doctorId = doctor.Id, date = Tuesday }, Json);
        Clock.Advance(TimeSpan.FromMinutes(1));
        await ClientFor(secondInLine).PostAsJsonAsync("/api/v1/waitlist", new { doctorId = doctor.Id, date = Tuesday }, Json);
        var duplicate = await ClientFor(firstInLine).PostAsJsonAsync("/api/v1/waitlist", new { doctorId = doctor.Id, date = Tuesday }, Json);

        await ClientFor(booker).PostAsync($"/api/v1/appointments/{appointment.Id}/cancel", null);
        await DrainOutboxAsync();

        Assert.Equal(HttpStatusCode.Created, join.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);

        var inbox = await ClientFor(firstInLine).GetFromJsonAsync<GetMyNotifications.Response>("/api/v1/notifications", Json);
        var opened = Assert.Single(inbox!.Items);
        Assert.Equal("A slot just opened up", opened.Title);
        Assert.Equal(1, inbox.UnreadCount);

        var secondInbox = await ClientFor(secondInLine).GetFromJsonAsync<GetMyNotifications.Response>("/api/v1/notifications", Json);
        Assert.Empty(secondInbox!.Items);

        var entries = await ClientFor(firstInLine).GetFromJsonAsync<List<WaitlistEntryDto>>("/api/v1/waitlist/mine", Json);
        Assert.Equal(WaitlistStatus.Notified, Assert.Single(entries!).Status);
    }

    [Fact]
    public async Task Waitlist_cannot_be_joined_for_a_past_day()
    {
        var doctor = await CreateDoctorAsync();

        var response = await ClientFor(await CreateUserAsync(UserRole.Patient))
            .PostAsJsonAsync("/api/v1/waitlist", new { doctorId = doctor.Id, date = Monday.AddDays(-1) }, Json);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
    }
}
