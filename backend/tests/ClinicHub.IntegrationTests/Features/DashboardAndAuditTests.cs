using System.Net.Http.Json;
using ClinicHub.Api.Common.Http;
using ClinicHub.Api.Domain;
using ClinicHub.Api.Features.Audit;
using ClinicHub.Api.Features.Dashboard;
using ClinicHub.IntegrationTests.Infrastructure;

namespace ClinicHub.IntegrationTests.Features;

public sealed class DashboardAndAuditTests(ClinicHubApiFactory factory) : IntegrationTest(factory)
{
    [Fact]
    public async Task Dashboard_aggregates_appointments_with_dapper_sql()
    {
        var busy = await CreateDoctorAsync("Dr. Busy");
        var quiet = await CreateDoctorAsync("Dr. Quiet");
        var patient = await CreateUserAsync(UserRole.Patient);
        var lastWeek = Monday.AddDays(-7);
        await CreateAppointmentAsync(busy, patient, At(lastWeek, 9), AppointmentStatus.Completed);
        await CreateAppointmentAsync(busy, patient, At(lastWeek, 10), AppointmentStatus.Completed);
        await CreateAppointmentAsync(busy, patient, At(lastWeek, 11), AppointmentStatus.NoShow);
        await CreateAppointmentAsync(busy, patient, At(lastWeek.AddDays(1), 9), AppointmentStatus.Cancelled);
        await CreateAppointmentAsync(quiet, patient, At(Monday.AddDays(1), 9));
        await CreateAppointmentAsync(quiet, patient, At(Monday.AddDays(30), 9)); // outside the period

        var stats = await ClientFor(await CreateUserAsync(UserRole.Admin))
            .GetFromJsonAsync<GetDashboardStats.Response>($"/api/v1/dashboard/stats?from={lastWeek:yyyy-MM-dd}&to={Monday.AddDays(6):yyyy-MM-dd}", Json);

        var summary = stats!.Summary;
        Assert.Equal(5, summary.TotalAppointments);
        Assert.Equal((1, 2, 1, 1), (summary.Scheduled, summary.Completed, summary.Cancelled, summary.NoShow));
        Assert.Equal(0.3333m, summary.NoShowRate);
        Assert.Equal(2, summary.ActiveDoctors);
        Assert.Equal(1, summary.UpcomingNext7Days);

        Assert.Equal([lastWeek, lastWeek.AddDays(1), Monday.AddDays(1)], stats.PerDay.Select(d => DateOnly.FromDateTime(d.Day)));
        Assert.Equal(3, stats.PerDay[0].Total);

        var top = stats.BusiestDoctors[0];
        Assert.Equal(("Dr. Busy", 3), (top.DoctorName, top.Appointments)); // cancelled rows excluded
    }

    [Fact]
    public async Task Dashboard_rejects_an_inverted_period()
    {
        var response = await ClientFor(await CreateUserAsync(UserRole.Admin))
            .GetAsync($"/api/v1/dashboard/stats?from={Monday:yyyy-MM-dd}&to={Monday.AddDays(-1):yyyy-MM-dd}");

        Assert.Equal(System.Net.HttpStatusCode.UnprocessableEntity, response.StatusCode);
    }

    [Fact]
    public async Task Audit_log_is_paged_newest_first_and_filterable_by_action()
    {
        var doctor = await CreateDoctorAsync();
        var patient = await CreateUserAsync(UserRole.Patient);
        var client = ClientFor(patient);
        foreach (var hour in new[] { 9, 10, 11 })
        {
            (await client.PostAsJsonAsync("/api/v1/appointments", new { doctorId = doctor.Id, startTime = At(Monday.AddDays(1), hour) }, Json))
                .EnsureSuccessStatusCode();
        }
        var appointmentId = (await WithDbAsync(db => Task.FromResult(db.Appointments.Min(a => a.Id))));
        (await client.PostAsync($"/api/v1/appointments/{appointmentId}/cancel", null)).EnsureSuccessStatusCode();
        var admin = ClientFor(await CreateUserAsync(UserRole.Admin));

        var page = await admin.GetFromJsonAsync<PagedResult<AuditLogEntryDto>>("/api/v1/audit?page=1&pageSize=2", Json);
        var cancellations = await admin.GetFromJsonAsync<PagedResult<AuditLogEntryDto>>($"/api/v1/audit?action={AuditActions.AppointmentCancelled}", Json);

        Assert.Equal(4, page!.TotalCount);
        Assert.Equal(2, page.Items.Count);
        Assert.Equal(AuditActions.AppointmentCancelled, page.Items[0].Action);
        Assert.Equal(patient.FullName, page.Items[0].UserName);
        Assert.False(string.IsNullOrEmpty(page.Items[0].CorrelationId));
        Assert.Single(cancellations!.Items);
    }
}
