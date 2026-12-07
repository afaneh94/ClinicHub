using System.Net;
using System.Net.Http.Json;
using ClinicHub.Api.Domain;
using ClinicHub.Api.Features.Appointments;
using ClinicHub.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace ClinicHub.IntegrationTests.Features;

public sealed class BookingTests(ClinicHubApiFactory factory) : IntegrationTest(factory)
{
    private static Task<HttpResponseMessage> BookAsync(HttpClient client, Doctor doctor, DateTime start) =>
        client.PostAsJsonAsync("/api/v1/appointments", new { doctorId = doctor.Id, startTime = start, reason = "Check-up" }, Json);

    [Fact]
    public async Task Booking_a_free_slot_returns_201_with_location_audit_and_outbox_event()
    {
        var doctor = await CreateDoctorAsync();
        var patient = await CreateUserAsync(UserRole.Patient);

        var response = await BookAsync(ClientFor(patient), doctor, At(Monday, 9, 30));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var booked = await ReadAsync<AppointmentDto>(response);
        Assert.Equal($"/api/v1/appointments/{booked.Id}", response.Headers.Location?.OriginalString);
        Assert.Equal(At(Monday, 10), booked.EndTime);

        var (audit, outbox) = await WithDbAsync(async db => (
            await db.AuditLog.SingleAsync(),
            await db.OutboxMessages.SingleAsync()));
        Assert.Equal(AuditActions.AppointmentBooked, audit.Action);
        Assert.Equal(patient.Id, audit.UserId);
        Assert.Equal("AppointmentBooked", outbox.Type);
    }

    [Fact]
    public async Task Booking_a_taken_slot_is_409_and_an_off_grid_time_is_422()
    {
        var doctor = await CreateDoctorAsync();
        await CreateAppointmentAsync(doctor, await CreateUserAsync(UserRole.Patient), At(Monday, 9));
        var client = ClientFor(await CreateUserAsync(UserRole.Patient));

        Assert.Equal(HttpStatusCode.Conflict, (await BookAsync(client, doctor, At(Monday, 9))).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await BookAsync(client, doctor, At(Monday, 10, 15))).StatusCode);
    }

    [Fact]
    public async Task Times_with_an_offset_are_rejected_by_validation()
    {
        var doctor = await CreateDoctorAsync();
        var client = ClientFor(await CreateUserAsync(UserRole.Patient));

        var response = await client.PostAsJsonAsync("/api/v1/appointments",
            new { doctorId = doctor.Id, startTime = "2030-01-07T09:00:00Z" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Concurrent_requests_for_the_same_slot_produce_exactly_one_booking()
    {
        const int attempts = 12;
        var doctor = await CreateDoctorAsync();
        var clients = new List<HttpClient>();
        for (var i = 0; i < attempts; i++)
        {
            clients.Add(ClientFor(await CreateUserAsync(UserRole.Patient)));
        }

        using var start = new ManualResetEventSlim();
        var requests = clients.Select(client => Task.Run(async () =>
        {
            start.Wait();
            return await BookAsync(client, doctor, At(Monday, 11));
        })).ToList();
        start.Set();
        var responses = await Task.WhenAll(requests);

        Assert.Equal(1, responses.Count(r => r.StatusCode == HttpStatusCode.Created));
        Assert.Equal(attempts - 1, responses.Count(r => r.StatusCode == HttpStatusCode.Conflict));
        Assert.Equal(1, await WithDbAsync(db => db.Appointments.CountAsync(a => a.Status == AppointmentStatus.Scheduled)));
    }

    [Fact]
    public async Task The_filtered_unique_index_rejects_a_second_active_row_but_allows_cancelled_ones()
    {
        var doctor = await CreateDoctorAsync();
        var patient = await CreateUserAsync(UserRole.Patient);
        await CreateAppointmentAsync(doctor, patient, At(Monday, 9), AppointmentStatus.Cancelled);
        await CreateAppointmentAsync(doctor, patient, At(Monday, 9));

        await Assert.ThrowsAsync<DbUpdateException>(() => CreateAppointmentAsync(doctor, patient, At(Monday, 9)));
    }
}
