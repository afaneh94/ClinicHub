using System.Net.Http.Json;
using ClinicHub.Api.Domain;
using ClinicHub.Api.Features.Doctors;
using ClinicHub.IntegrationTests.Infrastructure;

namespace ClinicHub.IntegrationTests.Features;

public sealed class SlotsTests(ClinicHubApiFactory factory) : IntegrationTest(factory)
{
    private static async Task<List<DateTime>> GetSlotsAsync(HttpClient client, Doctor doctor, DateOnly date)
    {
        var response = await client.GetFromJsonAsync<GetAvailableSlots.Response>(
            $"/api/v1/doctors/{doctor.Id}/slots?date={date:yyyy-MM-dd}", Json);
        return response!.Slots.Select(s => s.Start).ToList();
    }

    [Fact]
    public async Task Returns_the_working_window_split_into_slots_minus_booked_ones()
    {
        var doctor = await CreateDoctorAsync();
        var patient = await CreateUserAsync(UserRole.Patient);
        await CreateAppointmentAsync(doctor, patient, At(Monday, 10));
        await CreateAppointmentAsync(doctor, patient, At(Monday, 11), AppointmentStatus.Cancelled); // frees its slot

        var slots = await GetSlotsAsync(ClientFor(patient), doctor, Monday);

        Assert.Equal(
            [At(Monday, 9), At(Monday, 9, 30), At(Monday, 10, 30), At(Monday, 11), At(Monday, 11, 30)],
            slots);
    }

    [Fact]
    public async Task Slots_that_have_started_disappear_as_the_clock_moves()
    {
        var doctor = await CreateDoctorAsync();
        Clock.Set(new DateTimeOffset(At(Monday, 10, 15), TimeSpan.Zero));
        var client = ClientFor(await CreateUserAsync(UserRole.Patient)); // token issued at the new "now"

        Assert.Equal([At(Monday, 10, 30), At(Monday, 11), At(Monday, 11, 30)], await GetSlotsAsync(client, doctor, Monday));
    }

    [Fact]
    public async Task Time_off_blocks_the_whole_day()
    {
        var doctor = await CreateDoctorAsync();
        var doctorClient = ClientFor(doctor);
        var block = await doctorClient.PostAsJsonAsync("/api/v1/schedule/time-off",
            new { startDate = Monday.AddDays(1), endDate = Monday.AddDays(2), reason = "Conference" }, Json);
        block.EnsureSuccessStatusCode();

        var client = ClientFor(await CreateUserAsync(UserRole.Patient));

        Assert.Empty(await GetSlotsAsync(client, doctor, Monday.AddDays(1)));
        Assert.Equal(6, (await GetSlotsAsync(client, doctor, Monday.AddDays(3))).Count);
    }

    [Fact]
    public async Task Weekends_without_availability_have_no_slots()
    {
        var doctor = await CreateDoctorAsync();

        var slots = await GetSlotsAsync(ClientFor(await CreateUserAsync(UserRole.Patient)), doctor, Monday.AddDays(5));

        Assert.Empty(slots);
    }
}
