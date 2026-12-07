using ClinicHub.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace ClinicHub.Api.Data;

public class ClinicHubDbContext(DbContextOptions<ClinicHubDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<Specialty> Specialties => Set<Specialty>();
    public DbSet<Doctor> Doctors => Set<Doctor>();
    public DbSet<DoctorAvailability> DoctorAvailability => Set<DoctorAvailability>();
    public DbSet<DoctorTimeOff> DoctorTimeOff => Set<DoctorTimeOff>();
    public DbSet<Appointment> Appointments => Set<Appointment>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<AuditLogEntry> AuditLog => Set<AuditLogEntry>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ClinicHubDbContext).Assembly);
    }
}
