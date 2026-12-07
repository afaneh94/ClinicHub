using ClinicHub.Api.Data;
using ClinicHub.Api.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace ClinicHub.Tests.TestSupport;

/// <summary>Builds an isolated in-memory database with one doctor (Mon 09:00-12:00, 30 min slots) and two patients.</summary>
public sealed class TestData : IDisposable
{
    /// <summary>A Monday, used as the reference "today" in handler tests.</summary>
    public static readonly DateOnly Monday = new(2026, 12, 7);

    public ClinicHubDbContext Db { get; }
    public Doctor Doctor { get; }
    public Doctor OtherDoctor { get; }
    public User Patient { get; }
    public User OtherPatient { get; }

    public TestData()
    {
        var options = new DbContextOptionsBuilder<ClinicHubDbContext>()
            .UseInMemoryDatabase($"clinichub-tests-{Guid.NewGuid()}")
            // Handlers wrap multi-step writes in transactions; the in-memory provider has none (the
            // real transactional behaviour is covered by the SQL Server integration tests).
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;
        Db = new ClinicHubDbContext(options);

        var specialty = new Specialty { Name = "General Practice" };
        Doctor = NewDoctor("doc.a@test.local", "Dr. Test A", specialty);
        OtherDoctor = NewDoctor("doc.b@test.local", "Dr. Test B", specialty);
        Patient = NewUser("pat.a@test.local", "Patient A", UserRole.Patient);
        OtherPatient = NewUser("pat.b@test.local", "Patient B", UserRole.Patient);

        Db.AddRange(Doctor, OtherDoctor, Patient, OtherPatient);
        Db.SaveChanges();
    }

    public Appointment AddAppointment(Doctor doctor, User patient, DateTime start, int minutes = 30,
        AppointmentStatus status = AppointmentStatus.Scheduled)
    {
        var appointment = new Appointment
        {
            DoctorId = doctor.Id,
            PatientId = patient.Id,
            StartTime = start,
            EndTime = start.AddMinutes(minutes),
            Status = status
        };
        Db.Appointments.Add(appointment);
        Db.SaveChanges();
        return appointment;
    }

    public User AddUser(string email, string name)
    {
        var user = NewUser(email, name, UserRole.Patient);
        Db.Users.Add(user);
        Db.SaveChanges();
        return user;
    }

    public static DateTime At(DateOnly date, int hour, int minute = 0) => date.ToDateTime(new TimeOnly(hour, minute));

    private static Doctor NewDoctor(string email, string name, Specialty specialty) => new()
    {
        User = NewUser(email, name, UserRole.Doctor),
        Specialty = specialty,
        Availability =
        [
            new DoctorAvailability
            {
                DayOfWeek = DayOfWeek.Monday,
                StartTime = new TimeOnly(9, 0),
                EndTime = new TimeOnly(12, 0),
                SlotMinutes = 30
            }
        ]
    };

    private static User NewUser(string email, string name, UserRole role) =>
        new() { Email = email, FullName = name, Role = role, PasswordHash = "not-used" };

    public void Dispose() => Db.Dispose();
}
