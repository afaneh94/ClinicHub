using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using ClinicHub.Api.Common.Auth;
using ClinicHub.Api.Common.Messaging;
using ClinicHub.Api.Data;
using ClinicHub.Api.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ClinicHub.IntegrationTests.Infrastructure;

/// <summary>Base class: fresh database contents and clock for every test, plus seeding and client helpers.</summary>
[Collection(ApiTestGroup.Name)]
public abstract class IntegrationTest(ClinicHubApiFactory factory) : IAsyncLifetime
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    /// <summary>Monday of the test week (see <see cref="TestTimeProvider.Start"/>).</summary>
    protected static readonly DateOnly Monday = DateOnly.FromDateTime(TestTimeProvider.Start.UtcDateTime);

    protected ClinicHubApiFactory Factory { get; } = factory;
    protected TestTimeProvider Clock => Factory.Clock;

    public Task InitializeAsync() => Factory.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    protected static DateTime At(DateOnly date, int hour, int minute = 0) => date.ToDateTime(new TimeOnly(hour, minute));

    protected HttpClient Anonymous() => Factory.CreateClient();

    protected HttpClient ClientFor(User user, int? doctorId = null)
    {
        using var scope = Factory.Services.CreateScope();
        var token = scope.ServiceProvider.GetRequiredService<ITokenService>().CreateAccessToken(user, doctorId);
        var client = Factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.AccessToken);
        return client;
    }

    protected HttpClient ClientFor(Doctor doctor) => ClientFor(doctor.User, doctor.Id);

    protected async Task<T> WithDbAsync<T>(Func<ClinicHubDbContext, Task<T>> action)
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        return await action(scope.ServiceProvider.GetRequiredService<ClinicHubDbContext>());
    }

    protected Task WithDbAsync(Func<ClinicHubDbContext, Task> action) =>
        WithDbAsync(async db => { await action(db); return true; });

    protected async Task<User> CreateUserAsync(UserRole role, string? email = null, string password = "Passw0rd!")
    {
        email ??= $"{role.ToString().ToLowerInvariant()}-{Guid.NewGuid():N}@test.local";
        return await WithDbAsync(async db =>
        {
            var user = new User { Email = email, FullName = $"Test {role} {email[..6]}", Role = role, CreatedAtUtc = Clock.GetUtcNow().UtcDateTime };
            user.PasswordHash = new PasswordService().Hash(user, password);
            db.Users.Add(user);
            await db.SaveChangesAsync();
            return user;
        });
    }

    /// <summary>A doctor working Monday to Friday, 09:00-12:00, in 30 minute slots.</summary>
    protected Task<Doctor> CreateDoctorAsync(string name = "Dr. Test") =>
        WithDbAsync(async db =>
        {
            var specialty = await db.Specialties.FirstOrDefaultAsync() ?? new Specialty { Name = "General Practice" };
            var doctor = new Doctor
            {
                User = new User
                {
                    Email = $"doctor-{Guid.NewGuid():N}@test.local",
                    FullName = name,
                    Role = UserRole.Doctor,
                    PasswordHash = "not-used",
                    CreatedAtUtc = Clock.GetUtcNow().UtcDateTime
                },
                Specialty = specialty,
                Availability = Enumerable.Range(1, 5).Select(day => new DoctorAvailability
                {
                    DayOfWeek = (DayOfWeek)day,
                    StartTime = new TimeOnly(9, 0),
                    EndTime = new TimeOnly(12, 0),
                    SlotMinutes = 30
                }).ToList()
            };
            db.Doctors.Add(doctor);
            await db.SaveChangesAsync();
            return doctor;
        });

    protected Task<Appointment> CreateAppointmentAsync(Doctor doctor, User patient, DateTime start,
        AppointmentStatus status = AppointmentStatus.Scheduled, string? notes = null) =>
        WithDbAsync(async db =>
        {
            var appointment = new Appointment
            {
                DoctorId = doctor.Id,
                PatientId = patient.Id,
                StartTime = start,
                EndTime = start.AddMinutes(30),
                Status = status,
                VisitNotes = notes,
                CreatedAtUtc = Clock.GetUtcNow().UtcDateTime
            };
            db.Appointments.Add(appointment);
            await db.SaveChangesAsync();
            return appointment;
        });

    protected async Task<int> DispatchOutboxAsync() =>
        await Factory.Services.GetRequiredService<OutboxDispatcher>().DispatchPendingAsync(CancellationToken.None);

    /// <summary>Drains the outbox completely (the test factory uses a small batch size).</summary>
    protected async Task DrainOutboxAsync()
    {
        while (await DispatchOutboxAsync() > 0)
        {
        }
    }

    protected static async Task<T> ReadAsync<T>(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<T>(Json))!;
}
