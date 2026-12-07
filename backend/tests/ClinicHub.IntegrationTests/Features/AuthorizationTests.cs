using System.Net;
using ClinicHub.Api.Domain;
using ClinicHub.IntegrationTests.Infrastructure;

namespace ClinicHub.IntegrationTests.Features;

public sealed class AuthorizationTests(ClinicHubApiFactory factory) : IntegrationTest(factory)
{
    public enum Caller { Anonymous, Patient, Doctor, Admin }

    [Theory]
    [InlineData(Caller.Anonymous, "/api/v1/appointments/mine", HttpStatusCode.Unauthorized)]
    [InlineData(Caller.Doctor, "/api/v1/appointments/mine", HttpStatusCode.Forbidden)]
    [InlineData(Caller.Patient, "/api/v1/appointments/mine", HttpStatusCode.OK)]
    [InlineData(Caller.Patient, "/api/v1/appointments/agenda", HttpStatusCode.Forbidden)]
    [InlineData(Caller.Doctor, "/api/v1/appointments/agenda", HttpStatusCode.OK)]
    [InlineData(Caller.Patient, "/api/v1/schedule/availability", HttpStatusCode.Forbidden)]
    [InlineData(Caller.Doctor, "/api/v1/appointments", HttpStatusCode.Forbidden)]
    [InlineData(Caller.Admin, "/api/v1/appointments", HttpStatusCode.OK)]
    [InlineData(Caller.Patient, "/api/v1/dashboard/stats", HttpStatusCode.Forbidden)]
    [InlineData(Caller.Admin, "/api/v1/dashboard/stats", HttpStatusCode.OK)]
    [InlineData(Caller.Doctor, "/api/v1/audit", HttpStatusCode.Forbidden)]
    [InlineData(Caller.Admin, "/api/v1/audit", HttpStatusCode.OK)]
    [InlineData(Caller.Admin, "/api/v1/waitlist/mine", HttpStatusCode.Forbidden)]
    [InlineData(Caller.Anonymous, "/api/v1/specialties", HttpStatusCode.OK)]
    public async Task Endpoints_enforce_roles(Caller caller, string url, HttpStatusCode expected)
    {
        var client = caller switch
        {
            Caller.Anonymous => Anonymous(),
            Caller.Doctor => ClientFor(await CreateDoctorAsync()),
            Caller.Patient => ClientFor(await CreateUserAsync(UserRole.Patient)),
            _ => ClientFor(await CreateUserAsync(UserRole.Admin))
        };

        var response = await client.GetAsync(url);

        Assert.Equal(expected, response.StatusCode);
    }

    [Fact]
    public async Task Patient_cannot_cancel_another_patients_appointment_and_learns_nothing_about_it()
    {
        var doctor = await CreateDoctorAsync();
        var owner = await CreateUserAsync(UserRole.Patient);
        var appointment = await CreateAppointmentAsync(doctor, owner, At(Monday.AddDays(1), 10));

        var response = await ClientFor(await CreateUserAsync(UserRole.Patient)).PostAsync($"/api/v1/appointments/{appointment.Id}/cancel", null);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
