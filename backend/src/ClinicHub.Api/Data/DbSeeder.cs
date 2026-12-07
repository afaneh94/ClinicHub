using ClinicHub.Api.Common.Auth;
using ClinicHub.Api.Common.Time;
using ClinicHub.Api.Domain;
using ClinicHub.Api.Domain.Scheduling;
using Microsoft.EntityFrameworkCore;

namespace ClinicHub.Api.Data;

/// <summary>
/// Seeds fictional demo data for local development. Appointment dates are generated relative to
/// "today" so the demo always has history, a busy current week and upcoming bookings.
/// </summary>
public sealed class DbSeeder(ClinicHubDbContext db, IPasswordService passwords, IClinicClock clock, ILogger<DbSeeder> logger)
{
    public async Task SeedAsync(CancellationToken ct = default)
    {
        if (await db.Users.AnyAsync(ct))
        {
            return;
        }

        logger.LogInformation("Seeding demo data...");
        var nowUtc = clock.UtcNow;

        var specialties = new Dictionary<string, Specialty>
        {
            ["Cardiology"] = new() { Name = "Cardiology", Description = "Heart and blood vessel care." },
            ["Dermatology"] = new() { Name = "Dermatology", Description = "Skin, hair and nail conditions." },
            ["Pediatrics"] = new() { Name = "Pediatrics", Description = "Care for infants, children and teens." },
            ["General Practice"] = new() { Name = "General Practice", Description = "Primary care and check-ups." }
        };
        db.Specialties.AddRange(specialties.Values);

        CreateUser("admin@clinichub.dev", "Admin123!", "Clinic Administrator", UserRole.Admin);

        var doctors = new[]
        {
            CreateDoctor("doctor1@clinichub.dev", "Dr. Amelia Hartwell", specialties["Cardiology"],
                "Fictional demo cardiologist focusing on preventive care.",
                Weekdays(DayOfWeek.Monday, DayOfWeek.Friday).Select(d => Window(d, 9, 0, 13, 0, 30))),
            CreateDoctor("doctor2@clinichub.dev", "Dr. Rowan Pikeley", specialties["Dermatology"],
                "Fictional demo dermatologist.",
                new[] { DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Thursday }.Select(d => Window(d, 13, 0, 17, 0, 20))),
            CreateDoctor("doctor3@clinichub.dev", "Dr. Selma Varnholt", specialties["Pediatrics"],
                "Fictional demo pediatrician.",
                Weekdays(DayOfWeek.Tuesday, DayOfWeek.Saturday).Select(d => Window(d, 8, 30, 12, 30, 30))
                    .Append(Window(DayOfWeek.Wednesday, 14, 0, 16, 0, 30)))
        };

        var today = clock.Today;
        doctors[1].TimeOff.Add(new DoctorTimeOff
        {
            StartDate = today.AddDays(10),
            EndDate = today.AddDays(12),
            Reason = "Conference"
        });

        var patients = new[]
        {
            CreateUser("patient@clinichub.dev", "Patient123!", "Jordan Example", UserRole.Patient),
            CreateUser("riley.quinn@example.test", "Patient123!", "Riley Quinnfield", UserRole.Patient),
            CreateUser("avery.stone@example.test", "Patient123!", "Avery Stonebrook", UserRole.Patient),
            CreateUser("morgan.ellis@example.test", "Patient123!", "Morgan Ellisworth", UserRole.Patient),
            CreateUser("casey.lane@example.test", "Patient123!", "Casey Lanemoor", UserRole.Patient)
        };

        await db.SaveChangesAsync(ct);

        GenerateAppointments(doctors, patients, today, clock.Now, nowUtc);
        await db.SaveChangesAsync(ct);

        logger.LogInformation("Seeded {Doctors} doctors, {Patients} patients and {Appointments} appointments.",
            doctors.Length, patients.Length, await db.Appointments.CountAsync(ct));

        User CreateUser(string email, string password, string fullName, UserRole role)
        {
            var user = new User { Email = email, FullName = fullName, Role = role, CreatedAtUtc = nowUtc };
            user.PasswordHash = passwords.Hash(user, password);
            db.Users.Add(user);
            return user;
        }

        Doctor CreateDoctor(string email, string fullName, Specialty specialty, string bio, IEnumerable<DoctorAvailability> windows)
        {
            var doctor = new Doctor
            {
                User = CreateUser(email, "Doctor123!", fullName, UserRole.Doctor),
                Specialty = specialty,
                Bio = bio,
                Availability = windows.ToList()
            };
            db.Doctors.Add(doctor);
            return doctor;
        }
    }

    private void GenerateAppointments(Doctor[] doctors, User[] patients, DateOnly today, DateTime now, DateTime nowUtc)
    {
        var random = new Random(2026); // deterministic layout relative to "today"
        var patientBookings = patients.ToDictionary(p => p.Id, _ => new List<TimeSlot>());
        string[] reasons = ["Routine check-up", "Follow-up visit", "Consultation", "Test results review", "Annual review"];
        string[] visitNotes =
        [
            "Blood pressure 128/82. Continue current plan, review in 3 months.",
            "Symptoms improving. Advised rest and fluids; return if no better within a week.",
            "Results within normal range. No follow-up needed.",
            "Discussed lifestyle changes. Repeat bloods in 6 weeks.",
            "Mild irritation noted. Topical treatment advised, follow-up in 2 weeks."
        ];

        for (var date = today.AddDays(-28); date <= today.AddDays(14); date = date.AddDays(1))
        {
            foreach (var doctor in doctors)
            {
                if (doctor.TimeOff.Any(t => t.Covers(date)))
                {
                    continue;
                }

                var windows = doctor.Availability.Select(a => new AvailabilityWindow(a.DayOfWeek, a.StartTime, a.EndTime, a.SlotMinutes));
                var slots = windows.Where(w => w.DayOfWeek == date.DayOfWeek).SelectMany(w => SlotCalculator.GenerateSlots(date, w));

                foreach (var slot in slots)
                {
                    if (random.NextDouble() > 0.35)
                    {
                        continue;
                    }

                    // The main demo patient gets a larger share so their screens are populated.
                    var patient = random.NextDouble() < 0.15 ? patients[0] : patients[random.Next(patients.Length)];
                    var bookings = patientBookings[patient.Id];
                    if (bookings.Any(b => SlotCalculator.Overlaps(b.Start, b.End, slot.Start, slot.End)))
                    {
                        continue;
                    }

                    var status = PickStatus(slot.Start <= now, random.NextDouble());
                    db.Appointments.Add(new Appointment
                    {
                        Doctor = doctor,
                        PatientId = patient.Id,
                        StartTime = slot.Start,
                        EndTime = slot.End,
                        Status = status,
                        Reason = reasons[random.Next(reasons.Length)],
                        VisitNotes = status == AppointmentStatus.Completed ? visitNotes[(slot.Start.DayOfYear + (slot.Start.Hour * 60 + slot.Start.Minute) / 20) % visitNotes.Length] : null,
                        CreatedAtUtc = nowUtc,
                        CancelledAtUtc = status == AppointmentStatus.Cancelled ? nowUtc : null
                    });

                    if (status != AppointmentStatus.Cancelled)
                    {
                        bookings.Add(slot);
                    }
                }
            }
        }
    }

    private static AppointmentStatus PickStatus(bool isPast, double roll) => isPast
        ? roll switch
        {
            < 0.78 => AppointmentStatus.Completed,
            < 0.90 => AppointmentStatus.NoShow,
            _ => AppointmentStatus.Cancelled
        }
        : roll < 0.9 ? AppointmentStatus.Scheduled : AppointmentStatus.Cancelled;

    private static IEnumerable<DayOfWeek> Weekdays(DayOfWeek first, DayOfWeek last) =>
        Enumerable.Range((int)first, last - first + 1).Select(d => (DayOfWeek)d);

    private static DoctorAvailability Window(DayOfWeek day, int startHour, int startMinute, int endHour, int endMinute, int slotMinutes) => new()
    {
        DayOfWeek = day,
        StartTime = new TimeOnly(startHour, startMinute),
        EndTime = new TimeOnly(endHour, endMinute),
        SlotMinutes = slotMinutes
    };
}
