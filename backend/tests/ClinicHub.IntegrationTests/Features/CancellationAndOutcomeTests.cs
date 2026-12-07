using System.Net;
using System.Net.Http.Json;
using ClinicHub.Api.Domain;
using ClinicHub.Api.Features.Appointments;
using ClinicHub.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace ClinicHub.IntegrationTests.Features;

public sealed class CancellationAndOutcomeTests(ClinicHubApiFactory factory) : IntegrationTest(factory)
{
    [Fact]
    public async Task Patient_can_cancel_more_than_two_hours_ahead_but_not_inside_the_cutoff()
    {
        var doctor = await CreateDoctorAsync();
        var patient = await CreateUserAsync(UserRole.Patient);
        var early = await CreateAppointmentAsync(doctor, patient, At(Monday, 11));
        var late = await CreateAppointmentAsync(doctor, patient, At(Monday, 9, 30));
        var client = ClientFor(patient);

        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsync($"/api/v1/appointments/{early.Id}/cancel", null)).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await client.PostAsync($"/api/v1/appointments/{late.Id}/cancel", null)).StatusCode);
    }

    [Fact]
    public async Task Admin_can_cancel_inside_the_cutoff_and_the_patient_is_notified()
    {
        var doctor = await CreateDoctorAsync();
        var patient = await CreateUserAsync(UserRole.Patient);
        var appointment = await CreateAppointmentAsync(doctor, patient, At(Monday, 9, 30));

        var response = await ClientFor(await CreateUserAsync(UserRole.Admin)).PostAsync($"/api/v1/appointments/{appointment.Id}/cancel", null);
        await DrainOutboxAsync();

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var notification = await WithDbAsync(db => db.Notifications.SingleAsync(n => n.UserId == patient.Id));
        Assert.Contains("clinic had to cancel", notification.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Doctor_records_an_outcome_only_once_the_appointment_has_started()
    {
        var doctor = await CreateDoctorAsync();
        var appointment = await CreateAppointmentAsync(doctor, await CreateUserAsync(UserRole.Patient), At(Monday, 9));
        var body = new { status = "Completed", visitNotes = "Blood pressure normal." };

        var tooEarly = await ClientFor(doctor).PatchAsJsonAsync($"/api/v1/appointments/{appointment.Id}/outcome", body, Json);
        Clock.Set(new DateTimeOffset(At(Monday, 9, 10), TimeSpan.Zero));
        var recorded = await ClientFor(doctor).PatchAsJsonAsync($"/api/v1/appointments/{appointment.Id}/outcome", body, Json);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, tooEarly.StatusCode);
        Assert.Equal(HttpStatusCode.OK, recorded.StatusCode);
        Assert.Equal(AppointmentStatus.Completed, (await ReadAsync<AppointmentDto>(recorded)).Status);
        Assert.True(await WithDbAsync(db => db.AuditLog.AnyAsync(a => a.Action == AuditActions.AppointmentOutcomeRecorded)));
    }

    [Fact]
    public async Task Doctor_cannot_touch_another_doctors_appointment()
    {
        var owner = await CreateDoctorAsync("Dr. Owner");
        var other = await CreateDoctorAsync("Dr. Other");
        var appointment = await CreateAppointmentAsync(owner, await CreateUserAsync(UserRole.Patient), At(Monday, 9));
        Clock.Set(new DateTimeOffset(At(Monday, 9, 10), TimeSpan.Zero));

        var response = await ClientFor(other).PatchAsJsonAsync($"/api/v1/appointments/{appointment.Id}/outcome",
            new { status = "NoShow" }, Json);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Viewing_visit_notes_on_the_agenda_is_audited_and_admins_never_see_notes()
    {
        var doctor = await CreateDoctorAsync();
        var patient = await CreateUserAsync(UserRole.Patient);
        var past = Monday.AddDays(-3);
        await CreateAppointmentAsync(doctor, patient, At(past, 9), AppointmentStatus.Completed, notes: "Follow up in 6 weeks.");
        await CreateAppointmentAsync(doctor, patient, At(past, 10), AppointmentStatus.NoShow);

        var agenda = await ReadAsync<GetDoctorAgenda.Response>(await ClientFor(doctor).GetAsync($"/api/v1/appointments/agenda?date={past:yyyy-MM-dd}"));
        var adminList = await ClientFor(await CreateUserAsync(UserRole.Admin))
            .GetFromJsonAsync<ClinicHub.Api.Common.Http.PagedResult<AppointmentDto>>("/api/v1/appointments", Json);

        Assert.Equal(2, agenda.Appointments.Count);
        var views = await WithDbAsync(db => db.AuditLog.Where(a => a.Action == AuditActions.VisitNotesViewed).ToListAsync());
        Assert.Equal(doctor.UserId, Assert.Single(views).UserId);
        Assert.All(adminList!.Items, a => Assert.Null(a.VisitNotes));
    }
}
