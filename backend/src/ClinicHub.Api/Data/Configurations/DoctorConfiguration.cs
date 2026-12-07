using ClinicHub.Api.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ClinicHub.Api.Data.Configurations;

public class DoctorConfiguration : IEntityTypeConfiguration<Doctor>
{
    public void Configure(EntityTypeBuilder<Doctor> builder)
    {
        builder.Property(d => d.Bio).HasMaxLength(1000);

        builder.HasOne(d => d.User)
            .WithOne(u => u.DoctorProfile)
            .HasForeignKey<Doctor>(d => d.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(d => d.Specialty)
            .WithMany(s => s.Doctors)
            .HasForeignKey(d => d.SpecialtyId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public class DoctorAvailabilityConfiguration : IEntityTypeConfiguration<DoctorAvailability>
{
    public void Configure(EntityTypeBuilder<DoctorAvailability> builder)
    {
        builder.ToTable("DoctorAvailability", t =>
        {
            t.HasCheckConstraint("CK_DoctorAvailability_TimeRange", "[EndTime] > [StartTime]");
            t.HasCheckConstraint("CK_DoctorAvailability_SlotMinutes", "[SlotMinutes] BETWEEN 5 AND 240");
        });

        builder.Property(a => a.DayOfWeek).HasConversion<byte>();
        builder.HasIndex(a => new { a.DoctorId, a.DayOfWeek });

        builder.HasOne(a => a.Doctor)
            .WithMany(d => d.Availability)
            .HasForeignKey(a => a.DoctorId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class DoctorTimeOffConfiguration : IEntityTypeConfiguration<DoctorTimeOff>
{
    public void Configure(EntityTypeBuilder<DoctorTimeOff> builder)
    {
        builder.ToTable("DoctorTimeOff", t =>
            t.HasCheckConstraint("CK_DoctorTimeOff_DateRange", "[EndDate] >= [StartDate]"));

        builder.Property(t => t.Reason).HasMaxLength(200);
        builder.HasIndex(t => new { t.DoctorId, t.StartDate });

        builder.HasOne(t => t.Doctor)
            .WithMany(d => d.TimeOff)
            .HasForeignKey(t => t.DoctorId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
